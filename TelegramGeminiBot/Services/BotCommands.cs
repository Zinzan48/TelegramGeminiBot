using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace TelegramGeminiBot.Services;

public enum BotCommandKind
{
    /// <summary>Not a command: an ordinary message.</summary>
    None,
    Start,
    Help,
    Reset,
    Privacy,

    /// <summary>Any other command, or one addressed to another bot. Handled like a normal message.</summary>
    Other
}

/// <summary>Recognises the commands the bot handles itself, without asking the AI.</summary>
public static class BotCommands
{
    /// <summary>Registered with Telegram (<c>setMyCommands</c>) so they appear in the command menu.</summary>
    public static IReadOnlyList<BotCommand> Menu(bool historyEnabled)
    {
        var commands = new List<BotCommand> { new() { Command = "help", Description = "How to use this bot" } };
        if (historyEnabled)
        {
            commands.Add(new() { Command = "reset", Description = "Clear this chat's history" });
        }

        commands.Add(new() { Command = "privacy", Description = "How your messages are handled" });
        return commands;
    }

    public static BotCommandKind Parse(Message message, string text, string botUsername)
    {
        var entities = message.Entities ?? message.CaptionEntities;
        var leading = entities?.FirstOrDefault(e => e.Type == MessageEntityType.BotCommand && e.Offset == 0);
        if (leading is null || leading.Length <= 1 || leading.Length > text.Length)
        {
            return BotCommandKind.None;
        }

        // "/reset" or "/reset@my_bot"; a command for another bot is not ours to run.
        var command = text.Substring(1, leading.Length - 1);
        var at = command.IndexOf('@');
        if (at >= 0)
        {
            var target = command[(at + 1)..];
            if (string.IsNullOrWhiteSpace(botUsername) || !string.Equals(target, botUsername, StringComparison.OrdinalIgnoreCase))
            {
                return BotCommandKind.Other;
            }

            command = command[..at];
        }

        return command.ToLowerInvariant() switch
        {
            "start" => BotCommandKind.Start,
            "help" => BotCommandKind.Help,
            "reset" => BotCommandKind.Reset,
            "privacy" => BotCommandKind.Privacy,
            _ => BotCommandKind.Other
        };
    }

    public static string HelpText(string botUsername, bool historyEnabled)
    {
        var mention = string.IsNullOrWhiteSpace(botUsername) ? "me" : "@" + botUsername;
        var lines = new List<string>
        {
            "Send me a message and I'll answer it.",
            $"In a group, mention {mention} so I know the message is for me.",
            DataNotice(historyEnabled)
        };

        if (historyEnabled)
        {
            lines.Add("/reset clears this chat's history (group admins only).");
        }

        lines.Add("/privacy shows how your messages are handled.");
        lines.Add("/help shows this message.");
        return string.Join('\n', lines);
    }

    public static string PrivacyText(string? privacyPolicyUrl, bool historyEnabled)
    {
        var lines = new List<string> { DataNotice(historyEnabled) };
        if (historyEnabled)
        {
            lines.Add("/reset deletes this chat's stored messages.");
        }

        lines.Add(string.IsNullOrWhiteSpace(privacyPolicyUrl)
            ? "The operator of this bot has not published a privacy policy yet."
            : "Privacy policy: " + privacyPolicyUrl.Trim());
        return string.Join('\n', lines);
    }

    private static string DataNotice(bool historyEnabled) => historyEnabled
        ? "Your messages are sent to Google's AI service to answer them, and recent messages are stored on the operator's machine."
        : "Your messages are sent to Google's AI service to answer them. Nothing is stored after the reply.";
}
