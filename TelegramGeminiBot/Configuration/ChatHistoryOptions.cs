using System.ComponentModel.DataAnnotations;
using TelegramGeminiBot.Storage;

namespace TelegramGeminiBot.Configuration;

public sealed class ChatHistoryOptions : IValidatableObject
{
    /// <summary>False keeps nothing on disk: every message is answered without earlier context.</summary>
    public bool Enabled { get; init; } = true;

    [Required]
    public string DatabasePath { get; init; } = "data\\chat-history.db";

    [Range(1, 200)]
    public int MaxMessages { get; init; } = 20;

    /// <summary>
    /// Base64-encoded 32-byte key. When set, message text and sender names are stored encrypted
    /// (AES-256-GCM). Keep it out of appsettings.json: use user-secrets or the
    /// <c>ChatHistory__EncryptionKey</c> environment variable, so key and database are stored apart.
    /// </summary>
    public string EncryptionKey { get; init; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(EncryptionKey) && !HistoryCipher.TryParseKey(EncryptionKey, out _))
        {
            yield return new ValidationResult(HistoryCipher.InvalidKeyMessage, [nameof(EncryptionKey)]);
        }
    }
}
