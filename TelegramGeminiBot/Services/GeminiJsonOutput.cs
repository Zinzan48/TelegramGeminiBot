using System.Text.Json;

namespace TelegramGeminiBot.Services;

/// <summary>
/// Reads Gemini CLI <c>--output-format json</c> output: one object with <c>response</c> (the answer),
/// <c>stats</c>, and <c>error</c> when the request failed.
/// </summary>
public static class GeminiJsonOutput
{
    /// <summary>Returns the answer, or throws <see cref="InvalidOperationException"/> with the CLI's error.</summary>
    public static string ParseResponse(string standardOutput)
    {
        var json = ExtractObject(standardOutput)
            ?? throw new InvalidOperationException("gemini CLI did not return a JSON object.");

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("gemini CLI returned invalid JSON.", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("gemini CLI did not return a JSON object.");
            }

            if (root.TryGetProperty("error", out var error) && error.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
            {
                var message = error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String
                    ? m.GetString()
                    : error.ToString();
                throw new InvalidOperationException("gemini CLI error: " + message);
            }

            if (root.TryGetProperty("response", out var response) && response.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(response.GetString()))
            {
                return response.GetString()!.Trim();
            }

            throw new InvalidOperationException("gemini CLI returned JSON without a response.");
        }
    }

    // The CLI may print warnings before the object; take the outermost {...}.
    private static string? ExtractObject(string text)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        return start >= 0 && end > start ? text[start..(end + 1)] : null;
    }
}
