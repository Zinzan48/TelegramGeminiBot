namespace TelegramGeminiBot.Storage;

/// <param name="Sender">Display name of the group member who wrote a user message; null in private chats and for the bot.</param>
public sealed record ChatMessage(string Role, string Content, DateTimeOffset CreatedUtc, string? Sender = null);
