using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramGeminiBot.Configuration;
using TelegramGeminiBot.Services;
using TelegramGeminiBot.Storage;

namespace TelegramGeminiBot;

public sealed class Worker : BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly ILogger<Worker> _logger;
    private readonly BotOptions _botOptions;
    private readonly ChatHistoryOptions _historyOptions;
    private readonly ChatHistoryStore _historyStore;
    private readonly IAiCliRunner _gemini;
    private readonly ChatQueue _chatQueue;
    private readonly UserRateLimiter _rateLimiter;
    private readonly ConcurrentDictionary<Task, byte> _inFlight = new();
    private string _botUsername = string.Empty;
    private UpdateType[] _allowedUpdates = [UpdateType.Message];

    public Worker(
        ITelegramBotClient botClient,
        ILogger<Worker> logger,
        IOptions<BotOptions> botOptions,
        IOptions<ChatHistoryOptions> historyOptions,
        ChatHistoryStore historyStore,
        IAiCliRunner gemini,
        ChatQueue chatQueue,
        UserRateLimiter rateLimiter)
    {
        _botClient = botClient;
        _logger = logger;
        _botOptions = botOptions.Value;
        _historyOptions = historyOptions.Value;
        _historyStore = historyStore;
        _gemini = gemini;
        _chatQueue = chatQueue;
        _rateLimiter = rateLimiter;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_historyOptions.Enabled)
        {
            var encrypted = await _historyStore.InitializeAsync(stoppingToken);
            if (encrypted > 0)
            {
                _logger.LogInformation("Encrypted {Count} chat history rows stored before EncryptionKey was set.", encrypted);
            }
        }
        else
        {
            _logger.LogInformation("Chat history is off (ChatHistory:Enabled=false): nothing is stored and every message is answered on its own.");
        }

        var me = await _botClient.GetMe(stoppingToken);
        _botUsername = NormalizeUsername(_botOptions.Username, me.Username);
        _allowedUpdates = BuildAllowedUpdates();

        if (string.IsNullOrWhiteSpace(_botUsername))
        {
            _logger.LogWarning("Bot username is not available; group mention checks will fail.");
        }

        _logger.LogInformation("Bot connected as @{Username} (ID: {Id}).", me.Username, me.Id);
        _logger.LogInformation("Configuration: GroupMentionRequired={MentionRequired}, AllowedChatIds=[{ChatIds}], AllowAllChats={AllowAll}, AllowedUpdates=[{Updates}]",
            _botOptions.GroupMentionRequired,
            string.Join(", ", _botOptions.AllowedChatIds),
            _botOptions.AllowAllChats,
            string.Join(", ", _allowedUpdates));

        if (_botOptions.AllowedChatIds.Length == 0 && !_botOptions.AllowAllChats)
        {
            _logger.LogWarning(
                "AllowedChatIds is empty and AllowAllChats is false: the bot will ignore every chat. " +
                "Add your chat ID to AllowedChatIds (rejected chat IDs are logged at Information level).");
        }
        else if (_botOptions.AllowAllChats && _botOptions.AllowedChatIds.Length == 0)
        {
            _logger.LogWarning("AllowAllChats is true: any Telegram user can use this bot and your Gemini quota.");
        }

        try
        {
            await _botClient.SetMyCommands(BotCommands.Menu(_historyOptions.Enabled), cancellationToken: stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Could not register the command menu; commands still work when typed.");
        }

        int? offset = null;
        var backoff = new PollingBackoff();
        var conflictReported = false;

        while (!stoppingToken.IsCancellationRequested)
        {
            Update[] updates;
            try
            {
                updates = await _botClient.GetUpdates(offset: offset, timeout: 30, allowedUpdates: _allowedUpdates, cancellationToken: stoppingToken);
                backoff.Reset();
                conflictReported = false;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                var delay = backoff.NextDelay();
                if (ex is ApiRequestException { ErrorCode: 409 })
                {
                    // Telegram allows one getUpdates consumer per token; the other instance keeps winning.
                    if (!conflictReported)
                    {
                        _logger.LogCritical(
                            "Telegram rejected polling with 409 Conflict: another instance is using this bot token " +
                            "(or a webhook is set). Stop the other instance. Retrying with back-off up to {Max}s.",
                            PollingBackoff.Maximum.TotalSeconds);
                        conflictReported = true;
                    }
                    else
                    {
                        _logger.LogDebug("Still 409 Conflict; retrying in {Delay}s.", delay.TotalSeconds);
                    }
                }
                else
                {
                    _logger.LogError(ex, "Failed to poll updates; retrying in {Delay}s.", delay.TotalSeconds);
                }

                try
                {
                    await Task.Delay(delay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                continue;
            }

            foreach (var update in updates)
            {
                offset = update.Id + 1;

                // Run in the background so one slow chat doesn't hold up the rest. ChatQueue keeps
                // each chat in order; the runner caps how many CLI processes run at once.
                var task = HandleUpdateSafeAsync(update, stoppingToken);
                _inFlight.TryAdd(task, 0);
                _ = task.ContinueWith(t => _inFlight.TryRemove(t, out _), TaskScheduler.Default);
            }
        }

        await Task.WhenAll(_inFlight.Keys);
    }

    private async Task HandleUpdateSafeAsync(Update update, CancellationToken cancellationToken)
    {
        try
        {
            await HandleUpdateAsync(update, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to handle update {UpdateId}.", update.Id);
        }
    }

    private async Task HandleUpdateAsync(Update update, CancellationToken cancellationToken)
    {
        if (update.Message is not { } message)
        {
            return;
        }

        var text = message.Text ?? message.Caption;
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // Message text is user data, so only its length goes to the log.
        _logger.LogDebug("Received message (length {Length}) from user {UserId} in {ChatType} {ChatId}.",
            text.Length, message.From?.Id, message.Chat.Type, message.Chat.Id);

        if (!MessageFilter.IsChatAllowed(message.Chat.Id, _botOptions))
        {
            _logger.LogInformation("Ignored message from chat {ChatId} ({ChatType}): not in AllowedChatIds.",
                message.Chat.Id, message.Chat.Type);
            return;
        }

        if (!MessageFilter.ShouldProcess(message, text, _botUsername, _botOptions))
        {
            return;
        }

        switch (BotCommands.Parse(message, text, _botUsername))
        {
            case BotCommandKind.Start:
            case BotCommandKind.Help:
                await ReplyAsync(message, BotCommands.HelpText(_botUsername, _historyOptions.Enabled), cancellationToken);
                return;
            case BotCommandKind.Privacy:
                await ReplyAsync(message, BotCommands.PrivacyText(_botOptions.PrivacyPolicyUrl, _historyOptions.Enabled), cancellationToken);
                return;
            case BotCommandKind.Reset:
                await HandleResetAsync(message, cancellationToken);
                return;
        }

        text = MessageFilter.Normalize(text, message, _botUsername);
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var userId = message.From?.Id ?? message.Chat.Id;
        switch (_rateLimiter.TryAcquire(userId))
        {
            case RateLimitDecision.Limited:
                _logger.LogInformation("Rate limit hit for user {UserId} in chat {ChatId}.", userId, message.Chat.Id);
                await ReplyAsync(message, "Too many requests. Please wait a minute and try again.", cancellationToken);
                return;
            case RateLimitDecision.AlreadyNotified:
                _logger.LogDebug("Rate limit still active for user {UserId}; message dropped silently.", userId);
                return;
        }

        // History is kept per chat, so everyone in a group shares one history; the sender name lets
        // the AI tell group members apart.
        var chatId = message.Chat.Id;
        var sender = PromptBuilder.SenderName(message);

        // Shown while waiting for this chat's turn and while the CLI runs.
        var typing = TypingIndicator.Start(
            ct => _botClient.SendChatAction(message.Chat, ChatAction.Typing, cancellationToken: ct),
            TypingIndicator.DefaultInterval, _logger, cancellationToken);

        string response;
        try
        {
            using var gate = await _chatQueue.AcquireAsync(chatId, cancellationToken);

            var history = _historyOptions.Enabled
                ? await _historyStore.GetRecentMessagesAsync(chatId, _historyOptions.MaxMessages, cancellationToken)
                : [];
            var prompt = PromptBuilder.BuildPrompt(text, history, sender);

            try
            {
                response = await _gemini.RunAsync(prompt, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                await typing.DisposeAsync();
                _logger.LogWarning("AI CLI timed out for chat {ChatId}.", chatId);
                await ReplyAsync(message, "The AI took too long to answer. Please try again.", cancellationToken);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await typing.DisposeAsync();
                // The exception (which may include sign-in instructions) is for the operator's log only.
                _logger.LogError(ex, "AI CLI error for chat {ChatId}.", chatId);
                await ReplyAsync(message, "Something went wrong while asking the AI. Please try again later.", cancellationToken);
                return;
            }

            await typing.DisposeAsync();

            // Save the exchange only after Telegram accepted the reply. Holding the chat lock until
            // then keeps a concurrent /reset from being undone by this save.
            await ReplyFormattedAsync(message, response, cancellationToken);
            if (!_historyOptions.Enabled)
            {
                return;
            }

            await _historyStore.SaveExchangeAsync(chatId, text, sender, response, DateTimeOffset.UtcNow, _historyOptions.MaxMessages, cancellationToken);
        }
        finally
        {
            await typing.DisposeAsync();
        }
    }

    private async Task HandleResetAsync(Message message, CancellationToken cancellationToken)
    {
        if (!_historyOptions.Enabled)
        {
            await ReplyAsync(message, "Chat history is turned off, so there is nothing to clear.", cancellationToken);
            return;
        }

        if (!await IsAllowedToResetAsync(message, cancellationToken))
        {
            await ReplyAsync(message, "Only group admins can clear the history.", cancellationToken);
            return;
        }

        int removed;
        using (await _chatQueue.AcquireAsync(message.Chat.Id, cancellationToken))
        {
            removed = await _historyStore.ClearAsync(message.Chat.Id, cancellationToken);
        }

        _logger.LogInformation("History cleared for chat {ChatId} by user {UserId} ({Count} messages).",
            message.Chat.Id, message.From?.Id, removed);
        await ReplyAsync(message, "History cleared.", cancellationToken);
    }

    private async Task<bool> IsAllowedToResetAsync(Message message, CancellationToken cancellationToken)
    {
        if (message.Chat.Type == ChatType.Private)
        {
            return true;
        }

        // Anonymous group admins post as the group itself.
        if (message.SenderChat?.Id == message.Chat.Id)
        {
            return true;
        }

        if (message.From is null)
        {
            return false;
        }

        try
        {
            var member = await _botClient.GetChatMember(message.Chat, message.From.Id, cancellationToken);
            return member.IsAdmin;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Fail closed: without an answer from Telegram, treat the sender as a regular member.
            _logger.LogWarning(ex, "Could not check admin status of user {UserId} in chat {ChatId}.", message.From.Id, message.Chat.Id);
            return false;
        }
    }

    /// <summary>
    /// Sends <paramref name="text"/> in Telegram-sized chunks. In groups the first chunk quotes the
    /// message it answers, so it is clear who the reply is for.
    /// </summary>
    private async Task ReplyAsync(Message source, string text, CancellationToken cancellationToken)
    {
        var first = true;
        foreach (var chunk in TelegramMessageSplitter.Split(text))
        {
            await _botClient.SendMessage(source.Chat, chunk, replyParameters: QuoteIfGroup(source, first), cancellationToken: cancellationToken);
            first = false;
        }
    }

    /// <summary>
    /// Sends the AI's Markdown as Telegram HTML. A chunk Telegram refuses to parse (400) is resent as
    /// plain text, so a formatting mistake costs the styling, never the answer.
    /// </summary>
    private async Task ReplyFormattedAsync(Message source, string markdown, CancellationToken cancellationToken)
    {
        var first = true;
        foreach (var chunk in TelegramHtmlFormatter.SplitMarkdown(markdown))
        {
            var replyParameters = QuoteIfGroup(source, first);
            try
            {
                await _botClient.SendMessage(source.Chat, TelegramHtmlFormatter.ToHtml(chunk), ParseMode.Html,
                    replyParameters, cancellationToken: cancellationToken);
            }
            catch (ApiRequestException ex) when (ex.ErrorCode == 400)
            {
                _logger.LogWarning("Telegram rejected the formatted reply ({Reason}); sending it as plain text.", ex.Message);
                await _botClient.SendMessage(source.Chat, chunk, replyParameters: replyParameters, cancellationToken: cancellationToken);
            }

            first = false;
        }
    }

    private static ReplyParameters? QuoteIfGroup(Message source, bool firstChunk) =>
        firstChunk && source.Chat.Type is ChatType.Group or ChatType.Supergroup
            ? new ReplyParameters { MessageId = source.Id, AllowSendingWithoutReply = true }
            : null;

    private UpdateType[] BuildAllowedUpdates()
    {
        var updates = new List<UpdateType>();
        foreach (var raw in _botOptions.AllowedUpdates)
        {
            if (Enum.TryParse(raw, true, out UpdateType parsed))
            {
                updates.Add(parsed);
            }
            else
            {
                _logger.LogWarning("Unknown update type: {UpdateType}", raw);
            }
        }

        return updates.Count == 0 ? [UpdateType.Message] : updates.ToArray();
    }

    private static string NormalizeUsername(string configured, string? actual)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured.TrimStart('@');
        }

        return string.IsNullOrWhiteSpace(actual) ? string.Empty : actual.TrimStart('@');
    }
}
