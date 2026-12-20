using TelegramGeminiBot.Configuration;
using TelegramGeminiBot.Storage;

namespace TelegramGeminiBot.Services;

/// <summary>Facts about where settings came from, worked out once at startup.</summary>
public sealed record ComplianceSettings(bool EncryptionKeyInAppSettings);

/// <summary>
/// Settings that the Telegram and Google terms care about. These are warnings, not errors:
/// the bot still runs, but the operator is told what the terms expect and how to fix it.
/// </summary>
public static class ComplianceChecks
{
    /// <param name="encryptionKeyInAppSettings">True when appsettings*.json, which sits next to the database, holds the key.</param>
    /// <param name="offerNewKey">
    /// True only for the interactive doctor command. Startup results go to log files, which must never
    /// receive key material, so there the fix only says to run doctor.
    /// </param>
    public static IReadOnlyList<PreflightCheck> Check(BotOptions bot, GeminiOptions gemini, ChatHistoryOptions history,
        bool encryptionKeyInAppSettings, string? environmentApiKey, bool offerNewKey)
    {
        var checks = new List<PreflightCheck> { CheckHistory(history, encryptionKeyInAppSettings, offerNewKey) };

        checks.Add(string.IsNullOrWhiteSpace(bot.PrivacyPolicyUrl)
            ? new PreflightCheck("Privacy policy", CheckStatus.Warning,
                "PrivacyPolicyUrl is not set. Telegram requires every bot to have a privacy policy, and its default policy does not allow sending messages to Google.",
                "Publish a policy based on PRIVACY.template.md, set the same URL in @BotFather, then:" + Environment.NewLine +
                CommandHints.SetSetting("BotProfiles:0:PrivacyPolicyUrl", "<https://your-site/privacy>"))
            : new PreflightCheck("Privacy policy", CheckStatus.Ok, bot.PrivacyPolicyUrl));

        var usesGeminiApiKey = gemini.Backend == AiBackend.GeminiCli
            ? !string.IsNullOrWhiteSpace(gemini.GeminiApiKey) || !string.IsNullOrWhiteSpace(environmentApiKey)
            : gemini.AntigravityAuth == AntigravityAuth.GeminiApiKey;
        if (bot.AllowAllChats && usesGeminiApiKey)
        {
            checks.Add(new PreflightCheck("Gemini API terms", CheckStatus.Warning,
                "AllowAllChats is true with a Gemini API key. The Gemini API terms allow professional or business use only, " +
                "not apps likely to be used by people under 18, and on the free tier Google uses prompts for training and human review.",
                "List the chats you serve in AllowedChatIds instead, and use a paid API key when other people's messages are sent."));
        }

        return checks;
    }

    private static PreflightCheck CheckHistory(ChatHistoryOptions history, bool encryptionKeyInAppSettings, bool offerNewKey)
    {
        const string name = "Chat history storage";
        if (!history.Enabled)
        {
            return new PreflightCheck(name, CheckStatus.Ok, "Off: nothing is stored.");
        }

        var setNewKey = offerNewKey
            ? "Store this newly generated key outside appsettings.json:" + Environment.NewLine +
              CommandHints.SetSetting("ChatHistory:EncryptionKey", HistoryCipher.GenerateKey(), allowAppSettings: false) + Environment.NewLine +
              "Keep a copy: without it the history cannot be read."
            : $"Run `{CommandHints.Doctor()}` to generate a key and get the command that stores it outside appsettings.json.";

        if (string.IsNullOrWhiteSpace(history.EncryptionKey))
        {
            return new PreflightCheck(name, CheckStatus.Warning,
                "Messages are stored unencrypted. Telegram's bot developer terms (4.4a) require user data to be encrypted at rest, with the key kept apart.",
                setNewKey + " Or set ChatHistory:Enabled to false to store nothing.");
        }

        if (!HistoryCipher.TryParseKey(history.EncryptionKey, out _))
        {
            return new PreflightCheck(name, CheckStatus.Error, HistoryCipher.InvalidKeyMessage,
                "If this database was never encrypted, replace the key. " + setNewKey);
        }

        return encryptionKeyInAppSettings
            ? new PreflightCheck(name, CheckStatus.Warning,
                "EncryptionKey is in appsettings.json, next to the database, so anyone who copies the folder gets both.",
                "Move it to user-secrets or the ChatHistory__EncryptionKey environment variable and remove it from appsettings.json.")
            : new PreflightCheck(name, CheckStatus.Ok, "Encrypted (AES-256-GCM).");
    }
}
