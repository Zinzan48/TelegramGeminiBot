namespace TelegramGeminiBot.Services;

/// <summary>
/// Commands shown in fix instructions. A source checkout runs in Development (user-secrets,
/// <c>dotnet run</c>); a release download runs in Production and has no project file.
/// </summary>
public static class CommandHints
{
    /// <summary>Set once at startup from the host environment.</summary>
    public static bool IsDevelopment { get; set; } = true;

    public static string Doctor(bool install = false) => Doctor(install, IsDevelopment, OperatingSystem.IsWindows());

    public static string Doctor(bool install, bool isDevelopment, bool isWindows)
    {
        var command = isDevelopment
            ? "dotnet run --project TelegramGeminiBot -- doctor"
            : (isWindows ? @".\TelegramGeminiBot.exe" : "./TelegramGeminiBot") + " doctor";
        return install ? command + " --install" : command;
    }

    public static string SetSetting(string key, string placeholder, bool allowAppSettings = true) =>
        SetSetting(key, placeholder, IsDevelopment, allowAppSettings);

    /// <param name="allowAppSettings">False for secrets that must not sit next to the data they protect.</param>
    public static string SetSetting(string key, string placeholder, bool isDevelopment, bool allowAppSettings = true) => isDevelopment
        ? $"dotnet user-secrets --project TelegramGeminiBot set \"{key}\" \"{placeholder}\""
        : $"Set the environment variable {key.Replace(":", "__")} to {placeholder}" +
          (allowAppSettings ? ", or put it in appsettings.json next to the program." : ".");
}
