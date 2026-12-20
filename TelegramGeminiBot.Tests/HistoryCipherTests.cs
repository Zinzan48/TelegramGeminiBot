using System.Security.Cryptography;
using TelegramGeminiBot.Configuration;
using TelegramGeminiBot.Storage;

namespace TelegramGeminiBot.Tests;

public class HistoryCipherTests
{
    private static HistoryCipher NewCipher() => HistoryCipher.FromSetting(HistoryCipher.GenerateKey())!;

    [Theory]
    [InlineData("hello")]
    [InlineData("")]
    [InlineData("中文 emoji 😀 and <tags> & quotes \"")]
    public void RoundTrips(string text)
    {
        var cipher = NewCipher();

        var stored = cipher.Encrypt(text, 42);

        Assert.StartsWith(HistoryCipher.Prefix, stored);
        if (text.Length > 0)
        {
            Assert.False(stored.Contains(text, StringComparison.Ordinal));
        }

        Assert.Equal(text, cipher.Decrypt(stored, 42));
    }

    [Fact]
    public void SameTextEncryptsDifferentlyEachTime()
    {
        var cipher = NewCipher();

        Assert.NotEqual(cipher.Encrypt("same", 1), cipher.Encrypt("same", 1));
    }

    [Fact]
    public void RowMovedToAnotherChat_DoesNotDecrypt()
    {
        var cipher = NewCipher();
        var stored = cipher.Encrypt("secret", 1);

        Assert.ThrowsAny<CryptographicException>(() => cipher.Decrypt(stored, 2));
    }

    [Fact]
    public void WrongKey_DoesNotDecrypt()
    {
        var stored = NewCipher().Encrypt("secret", 1);

        Assert.ThrowsAny<CryptographicException>(() => NewCipher().Decrypt(stored, 1));
    }

    [Fact]
    public void PlainTextStartingWithThePrefix_IsNotTakenForCiphertext()
    {
        Assert.False(HistoryCipher.IsEncrypted("enc:v1: is how we label things"));
        Assert.False(HistoryCipher.IsEncrypted("enc:v1:abc"));
        Assert.False(HistoryCipher.IsEncrypted("hello"));
    }

    [Theory]
    [InlineData("not base64!")]
    [InlineData("AAAA")]
    public void InvalidKeys_AreRejected(string key)
    {
        Assert.Throws<FormatException>(() => HistoryCipher.FromSetting(key));
        Assert.Contains(new ChatHistoryOptions { EncryptionKey = key }.Validate(new(new object())), r => r.ErrorMessage == HistoryCipher.InvalidKeyMessage);
    }

    [Fact]
    public void EmptyKey_MeansNoEncryption()
    {
        Assert.Null(HistoryCipher.FromSetting(""));
        Assert.Empty(new ChatHistoryOptions().Validate(new(new object())));
    }
}
