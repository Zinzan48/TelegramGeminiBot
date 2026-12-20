using Microsoft.Data.Sqlite;
using TelegramGeminiBot.Storage;

namespace TelegramGeminiBot.Tests;

public sealed class ChatHistoryStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tgb-tests-" + Guid.NewGuid().ToString("N"));
    private readonly ChatHistoryStore _store;

    public ChatHistoryStoreTests()
    {
        _store = new ChatHistoryStore(Path.Combine(_directory, "history.db"));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort cleanup of the temp database.
        }
    }

    [Fact]
    public async Task MessagesSharingATimestamp_KeepInsertionOrder()
    {
        await _store.InitializeAsync(CancellationToken.None);
        var now = DateTimeOffset.UtcNow;

        for (var i = 0; i < 3; i++)
        {
            await _store.AddMessageAsync(1, "User", $"q{i}", now, CancellationToken.None);
            await _store.AddMessageAsync(1, "Assistant", $"a{i}", now, CancellationToken.None);
        }

        var history = await _store.GetRecentMessagesAsync(1, 10, CancellationToken.None);

        Assert.Equal(["q0", "a0", "q1", "a1", "q2", "a2"], history.Select(m => m.Content));
    }

    [Fact]
    public async Task Trim_KeepsOnlyMostRecentMessagesOfThatChat()
    {
        await _store.InitializeAsync(CancellationToken.None);
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < 5; i++)
        {
            await _store.AddMessageAsync(1, "User", $"m{i}", now, CancellationToken.None);
        }

        await _store.AddMessageAsync(2, "User", "other chat", now, CancellationToken.None);

        await _store.TrimHistoryAsync(1, 2, CancellationToken.None);

        Assert.Equal(["m3", "m4"], (await _store.GetRecentMessagesAsync(1, 10, CancellationToken.None)).Select(m => m.Content));
        Assert.Single(await _store.GetRecentMessagesAsync(2, 10, CancellationToken.None));
    }

    [Fact]
    public async Task SaveExchange_StoresBothRoles_AndTrims()
    {
        await _store.InitializeAsync(CancellationToken.None);
        var now = DateTimeOffset.UtcNow;

        for (var i = 0; i < 3; i++)
        {
            await _store.SaveExchangeAsync(1, $"q{i}", null, $"a{i}", now, 4, CancellationToken.None);
        }

        var history = await _store.GetRecentMessagesAsync(1, 10, CancellationToken.None);

        Assert.Equal(["q1", "a1", "q2", "a2"], history.Select(m => m.Content));
        Assert.Equal(["User", "Assistant", "User", "Assistant"], history.Select(m => m.Role));
    }

    [Fact]
    public async Task SaveExchange_Cancelled_LeavesNothingBehind()
    {
        await _store.InitializeAsync(CancellationToken.None);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _store.SaveExchangeAsync(1, "q", null, "a", DateTimeOffset.UtcNow, 10, cts.Token));

        Assert.Empty(await _store.GetRecentMessagesAsync(1, 10, CancellationToken.None));
    }

    [Fact]
    public async Task Clear_RemovesOnlyThatChat()
    {
        await _store.InitializeAsync(CancellationToken.None);
        var now = DateTimeOffset.UtcNow;
        await _store.SaveExchangeAsync(1, "q", null, "a", now, 10, CancellationToken.None);
        await _store.SaveExchangeAsync(2, "q", null, "a", now, 10, CancellationToken.None);

        var removed = await _store.ClearAsync(1, CancellationToken.None);

        Assert.Equal(2, removed);
        Assert.Empty(await _store.GetRecentMessagesAsync(1, 10, CancellationToken.None));
        Assert.Equal(2, (await _store.GetRecentMessagesAsync(2, 10, CancellationToken.None)).Count);
    }

    [Fact]
    public async Task SaveExchange_StoresSenderOfTheQuestionOnly()
    {
        await _store.InitializeAsync(CancellationToken.None);

        await _store.SaveExchangeAsync(1, "q", "Alice", "a", DateTimeOffset.UtcNow, 10, CancellationToken.None);

        var history = await _store.GetRecentMessagesAsync(1, 10, CancellationToken.None);
        Assert.Equal(["Alice", null], history.Select(m => m.Sender));
    }

    [Fact]
    public async Task Initialize_UpgradesADatabaseWithoutSenderColumn_AndKeepsItsRows()
    {
        var path = Path.Combine(_directory, "history.db");
        Directory.CreateDirectory(_directory);
        await using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            await connection.OpenAsync();
            var create = connection.CreateCommand();
            // Schema as shipped in 0.2.x.
            create.CommandText = @"
CREATE TABLE chat_messages (id INTEGER PRIMARY KEY AUTOINCREMENT, chat_id INTEGER NOT NULL, role TEXT NOT NULL, content TEXT NOT NULL, created_utc TEXT NOT NULL);
CREATE INDEX idx_chat_messages_chat_id_created_utc ON chat_messages(chat_id, created_utc DESC);
INSERT INTO chat_messages (chat_id, role, content, created_utc) VALUES (1, 'User', 'old question', '2026-01-01T00:00:00.0000000Z');";
            await create.ExecuteNonQueryAsync();
        }

        await _store.InitializeAsync(CancellationToken.None);
        await _store.SaveExchangeAsync(1, "new question", "Bob", "answer", DateTimeOffset.UtcNow, 10, CancellationToken.None);

        var history = await _store.GetRecentMessagesAsync(1, 10, CancellationToken.None);
        Assert.Equal(["old question", "new question", "answer"], history.Select(m => m.Content));
        Assert.Equal([null, "Bob", null], history.Select(m => m.Sender));
    }

    [Fact]
    public async Task Initialize_ReplacesUnusedIndex_AndIsRepeatable()
    {
        await _store.InitializeAsync(CancellationToken.None);
        await _store.InitializeAsync(CancellationToken.None);

        await using var connection = new SqliteConnection($"Data Source={Path.Combine(_directory, "history.db")}");
        await connection.OpenAsync();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'index' AND tbl_name = 'chat_messages' AND name LIKE 'idx_%';";
        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        Assert.Equal(["idx_chat_messages_chat_id_id"], names);
    }
}
