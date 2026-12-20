using Microsoft.Extensions.Configuration;
using TelegramGeminiBot.Configuration;
using TelegramGeminiBot.Services;
using TelegramGeminiBot.Storage;

namespace TelegramGeminiBot.Tests;

public class ComplianceChecksTests
{
    private static readonly string Key = HistoryCipher.GenerateKey();

    private static PreflightCheck? Find(IReadOnlyList<PreflightCheck> checks, string name) => checks.SingleOrDefault(c => c.Name == name);

    private static IReadOnlyList<PreflightCheck> Run(BotOptions? bot = null, GeminiOptions? gemini = null, ChatHistoryOptions? history = null,
        bool keyInAppSettings = false, string? envKey = null, bool offerNewKey = true) =>
        ComplianceChecks.Check(bot ?? new BotOptions { PrivacyPolicyUrl = "https://example.com/p" }, gemini ?? new GeminiOptions(),
            history ?? new ChatHistoryOptions { EncryptionKey = Key }, keyInAppSettings, envKey, offerNewKey);

    [Theory]
    [InlineData("")]
    [InlineData("AAAA")]
    public void StartupResults_NeverContainKeyMaterial(string configuredKey)
    {
        var check = Find(Run(history: new ChatHistoryOptions { EncryptionKey = configuredKey }, offerNewKey: false), "Chat history storage")!;

        var words = $"{check.Detail} {check.Fix}".Split([' ', '"', '\n', '\r', '`', ','], StringSplitOptions.RemoveEmptyEntries);
        Assert.DoesNotContain(words, w => HistoryCipher.TryParseKey(w.TrimEnd('.'), out _));
        Assert.Contains("doctor", check.Fix);
    }

    [Fact]
    public void FullyConfigured_HasNoWarnings()
    {
        Assert.All(Run(), c => Assert.Equal(CheckStatus.Ok, c.Status));
    }

    [Fact]
    public void UnencryptedHistory_Warns_AndOffersAFreshValidKey()
    {
        var check = Find(Run(history: new ChatHistoryOptions()), "Chat history storage")!;

        Assert.Equal(CheckStatus.Warning, check.Status);
        Assert.Contains("4.4a", check.Detail);
        var key = check.Fix!.Split('"').FirstOrDefault(part => HistoryCipher.TryParseKey(part, out _))
                  ?? check.Fix.Split(' ').FirstOrDefault(part => HistoryCipher.TryParseKey(part.TrimEnd(','), out _));
        Assert.NotNull(key);
    }

    [Fact]
    public void InvalidKey_IsAnError_NotEncrypted()
    {
        var check = Find(Run(history: new ChatHistoryOptions { EncryptionKey = "AAAA" }), "Chat history storage")!;

        Assert.Equal(CheckStatus.Error, check.Status);
    }

    [Fact]
    public void KeyHint_NeverSuggestsAppSettings()
    {
        var hint = CommandHints.SetSetting("ChatHistory:EncryptionKey", "k", isDevelopment: false, allowAppSettings: false);

        Assert.DoesNotContain("appsettings", hint);
        Assert.Contains("ChatHistory__EncryptionKey", hint);
    }

    [Fact]
    public void HistoryOff_IsFine_WithoutAKey()
    {
        Assert.Equal(CheckStatus.Ok, Find(Run(history: new ChatHistoryOptions { Enabled = false }), "Chat history storage")!.Status);
    }

    [Fact]
    public void KeyInAppSettings_Warns()
    {
        var check = Find(Run(keyInAppSettings: true), "Chat history storage")!;

        Assert.Equal(CheckStatus.Warning, check.Status);
        Assert.Contains("appsettings.json", check.Detail);
    }

    [Fact]
    public void MissingPrivacyPolicy_Warns()
    {
        var check = Find(Run(bot: new BotOptions()), "Privacy policy")!;

        Assert.Equal(CheckStatus.Warning, check.Status);
        Assert.Contains("PRIVACY.template.md", check.Fix);
    }

    [Theory]
    [InlineData(AiBackend.GeminiCli, AntigravityAuth.Account, "key", null, true)]
    [InlineData(AiBackend.GeminiCli, AntigravityAuth.Account, "", "env-key", true)]
    [InlineData(AiBackend.GeminiCli, AntigravityAuth.Account, "", null, false)] // Code Assist sign-in: other terms.
    [InlineData(AiBackend.Antigravity, AntigravityAuth.GeminiApiKey, "key", null, true)]
    public void AllowAllChatsWithAGeminiApiKey_Warns(AiBackend backend, AntigravityAuth auth, string apiKey, string? envKey, bool expected)
    {
        var bot = new BotOptions { AllowAllChats = true, PrivacyPolicyUrl = "https://example.com/p" };
        var gemini = new GeminiOptions { Backend = backend, AntigravityAuth = auth, GeminiApiKey = apiKey };

        var check = Find(Run(bot, gemini, envKey: envKey), "Gemini API terms");

        Assert.Equal(expected, check is { Status: CheckStatus.Warning });
    }

    [Fact]
    public void AllowListedChats_DoNotGetTheGeminiTermsWarning()
    {
        Assert.Null(Find(Run(gemini: new GeminiOptions { GeminiApiKey = "key" }), "Gemini API terms"));
    }

    [Fact]
    public void IsSetInAppSettings_SeesJsonFilesOnly()
    {
        var directory = Path.Combine(Path.GetTempPath(), "tgb-cfg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "appsettings.json"), """{ "ChatHistory": { "EncryptionKey": "" } }""");
            File.WriteAllText(Path.Combine(directory, "appsettings.Production.json"), """{ "ChatHistory": { "EncryptionKey": "abc" } }""");

            var fromJson = new ConfigurationBuilder().SetBasePath(directory)
                .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Production.json").Build();
            var fromMemory = new ConfigurationBuilder().SetBasePath(directory)
                .AddJsonFile("appsettings.json")
                .AddInMemoryCollection(new Dictionary<string, string?> { ["ChatHistory:EncryptionKey"] = "abc" }).Build();

            Assert.True(ProfileSetup.IsSetInAppSettings(fromJson, "ChatHistory:EncryptionKey"));
            Assert.False(ProfileSetup.IsSetInAppSettings(fromMemory, "ChatHistory:EncryptionKey"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
