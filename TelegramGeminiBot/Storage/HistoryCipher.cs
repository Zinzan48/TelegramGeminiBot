using System.Security.Cryptography;
using System.Text;

namespace TelegramGeminiBot.Storage;

/// <summary>
/// Encrypts chat history fields with AES-256-GCM. Each value gets a random 96-bit nonce and a
/// 128-bit tag, and the chat ID is bound as associated data, so a row copied into another chat no
/// longer decrypts. Stored form: <c>enc:v1:</c> + base64(nonce | ciphertext | tag).
/// </summary>
public sealed class HistoryCipher
{
    public const string Prefix = "enc:v1:";
    public const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key;

    public HistoryCipher(byte[] key)
    {
        if (key.Length != KeySize)
        {
            throw new ArgumentException($"The key must be {KeySize} bytes.", nameof(key));
        }

        _key = key.ToArray();
    }

    /// <summary>Returns null for an empty setting; throws <see cref="FormatException"/> for an invalid one.</summary>
    public static HistoryCipher? FromSetting(string? base64Key)
    {
        if (string.IsNullOrWhiteSpace(base64Key))
        {
            return null;
        }

        return TryParseKey(base64Key, out var key)
            ? new HistoryCipher(key)
            : throw new FormatException(InvalidKeyMessage);
    }

    public static bool TryParseKey(string? base64Key, out byte[] key)
    {
        key = [];
        if (string.IsNullOrWhiteSpace(base64Key))
        {
            return false;
        }

        try
        {
            key = Convert.FromBase64String(base64Key.Trim());
        }
        catch (FormatException)
        {
            return false;
        }

        return key.Length == KeySize;
    }

    public const string InvalidKeyMessage =
        "ChatHistory:EncryptionKey must be a base64-encoded 32-byte key. Run doctor to generate one.";

    public static string GenerateKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeySize));

    /// <summary>
    /// True when <paramref name="value"/> has the encrypted form. A plain message that merely starts
    /// with the prefix is not mistaken for one unless the rest is base64 long enough to hold nonce and tag.
    /// </summary>
    public static bool IsEncrypted(string? value)
    {
        if (value is null || !value.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var payload = value.AsSpan(Prefix.Length);
        var buffer = new byte[payload.Length];
        return Convert.TryFromBase64Chars(payload, buffer, out var written) && written >= NonceSize + TagSize;
    }

    public string Encrypt(string plaintext, long chatId)
    {
        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var output = new byte[NonceSize + plainBytes.Length + TagSize];
        var nonce = output.AsSpan(0, NonceSize);
        var cipher = output.AsSpan(NonceSize, plainBytes.Length);
        var tag = output.AsSpan(NonceSize + plainBytes.Length, TagSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plainBytes, cipher, tag, AssociatedData(chatId));
        return Prefix + Convert.ToBase64String(output);
    }

    /// <summary>Throws <see cref="CryptographicException"/> when the key or chat ID does not match.</summary>
    public string Decrypt(string stored, long chatId)
    {
        if (!IsEncrypted(stored))
        {
            throw new CryptographicException("The value is not in the encrypted format.");
        }

        var data = Convert.FromBase64String(stored[Prefix.Length..]);
        var nonce = data.AsSpan(0, NonceSize);
        var cipher = data.AsSpan(NonceSize, data.Length - NonceSize - TagSize);
        var tag = data.AsSpan(data.Length - TagSize, TagSize);
        var plain = new byte[cipher.Length];

        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain, AssociatedData(chatId));
        return Encoding.UTF8.GetString(plain);
    }

    private static byte[] AssociatedData(long chatId) => Encoding.ASCII.GetBytes("chat:" + chatId.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
