using Microsoft.Data.Sqlite;

namespace TelegramGeminiBot.Storage;

public sealed class ChatHistoryStore
{
    private readonly string _connectionString;

    public ChatHistoryStore(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("Database path is required.", nameof(databasePath));
        }

        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();
    }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var command = connection.CreateCommand();
        command.CommandText = @"
CREATE TABLE IF NOT EXISTS chat_messages (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    chat_id INTEGER NOT NULL,
    role TEXT NOT NULL,
    content TEXT NOT NULL,
    created_utc TEXT NOT NULL,
    sender TEXT NULL
);
-- Queries filter by chat and order by id; the older (chat_id, created_utc) index was never used.
DROP INDEX IF EXISTS idx_chat_messages_chat_id_created_utc;
CREATE INDEX IF NOT EXISTS idx_chat_messages_chat_id_id
    ON chat_messages(chat_id, id DESC);";

        await command.ExecuteNonQueryAsync(cancellationToken);

        // Databases created by 0.2.x and earlier have no sender column. Adding a nullable column keeps
        // existing rows and stays readable by older versions of the bot.
        var columns = connection.CreateCommand();
        columns.CommandText = "SELECT COUNT(*) FROM pragma_table_info('chat_messages') WHERE name = 'sender';";
        if (Convert.ToInt64(await columns.ExecuteScalarAsync(cancellationToken)) == 0)
        {
            var alter = connection.CreateCommand();
            alter.CommandText = "ALTER TABLE chat_messages ADD COLUMN sender TEXT NULL;";
            await alter.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Stores one question/answer pair and trims the chat to <paramref name="keepLast"/> messages
    /// in a single transaction, so a failure never leaves half an exchange behind.
    /// </summary>
    /// <param name="userSender">Display name of the group member who asked; null in private chats.</param>
    public async Task SaveExchangeAsync(long chatId, string userContent, string? userSender, string assistantContent, DateTimeOffset createdUtc, int keepLast, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await InsertAsync(connection, transaction, chatId, "User", userContent, userSender, createdUtc, cancellationToken);
        await InsertAsync(connection, transaction, chatId, "Assistant", assistantContent, null, createdUtc, cancellationToken);
        if (keepLast > 0)
        {
            await TrimAsync(connection, transaction, chatId, keepLast, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task AddMessageAsync(long chatId, string role, string content, DateTimeOffset createdUtc, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await InsertAsync(connection, null, chatId, role, content, null, createdUtc, cancellationToken);
    }

    public async Task<IReadOnlyList<ChatMessage>> GetRecentMessagesAsync(long chatId, int maxMessages, CancellationToken cancellationToken)
    {
        if (maxMessages <= 0)
        {
            return Array.Empty<ChatMessage>();
        }

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var command = connection.CreateCommand();
        command.CommandText = @"
SELECT role, content, created_utc, sender
FROM chat_messages
WHERE chat_id = $chatId
ORDER BY id DESC
LIMIT $limit;";
        command.Parameters.AddWithValue("$chatId", chatId);
        command.Parameters.AddWithValue("$limit", maxMessages);

        var results = new List<ChatMessage>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var role = reader.GetString(0);
            var content = reader.GetString(1);
            var createdUtcRaw = reader.GetString(2);
            var createdUtc = DateTimeOffset.Parse(createdUtcRaw, null, System.Globalization.DateTimeStyles.RoundtripKind);
            var sender = reader.IsDBNull(3) ? null : reader.GetString(3);
            results.Add(new ChatMessage(role, content, createdUtc, sender));
        }

        results.Reverse();
        return results;
    }

    /// <summary>Deletes every stored message of one chat and returns how many were removed.</summary>
    public async Task<int> ClearAsync(long chatId, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM chat_messages WHERE chat_id = $chatId;";
        command.Parameters.AddWithValue("$chatId", chatId);

        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task TrimHistoryAsync(long chatId, int keepLast, CancellationToken cancellationToken)
    {
        if (keepLast <= 0)
        {
            return;
        }

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await TrimAsync(connection, null, chatId, keepLast, cancellationToken);
    }

    private static async Task InsertAsync(SqliteConnection connection, SqliteTransaction? transaction, long chatId, string role, string content, string? sender, DateTimeOffset createdUtc, CancellationToken cancellationToken)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO chat_messages (chat_id, role, content, created_utc, sender) VALUES ($chatId, $role, $content, $createdUtc, $sender);";
        command.Parameters.AddWithValue("$chatId", chatId);
        command.Parameters.AddWithValue("$role", role);
        command.Parameters.AddWithValue("$content", content);
        command.Parameters.AddWithValue("$createdUtc", createdUtc.UtcDateTime.ToString("O"));
        command.Parameters.AddWithValue("$sender", (object?)sender ?? DBNull.Value);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task TrimAsync(SqliteConnection connection, SqliteTransaction? transaction, long chatId, int keepLast, CancellationToken cancellationToken)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
DELETE FROM chat_messages
WHERE chat_id = $chatId
AND id NOT IN (
    SELECT id FROM chat_messages
    WHERE chat_id = $chatId
    ORDER BY id DESC
    LIMIT $keepLast
);";
        command.Parameters.AddWithValue("$chatId", chatId);
        command.Parameters.AddWithValue("$keepLast", keepLast);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
