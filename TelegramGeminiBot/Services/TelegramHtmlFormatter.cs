using System.Text;
using System.Text.RegularExpressions;

namespace TelegramGeminiBot.Services;

/// <summary>
/// Turns the Markdown the AI writes into Telegram's HTML parse mode, using only tags Telegram has
/// long supported (b, i, s, code, pre, a). The conversion is deliberately conservative: anything it
/// does not recognise stays as escaped text, and the caller falls back to plain text if Telegram
/// still rejects the result.
/// </summary>
public static partial class TelegramHtmlFormatter
{
    /// <summary>
    /// Leaves room under Telegram's 4096-character limit for the fence lines added when a code block
    /// is split, which matters when a chunk has to be resent as plain text.
    /// </summary>
    public const int ChunkLength = 4000;

    /// <summary>
    /// Splits Markdown into chunks that each render on their own: a code block cut by the split is
    /// closed at the end of one chunk and reopened (with its language) at the start of the next.
    /// </summary>
    public static IReadOnlyList<string> SplitMarkdown(string markdown, int maxLength = ChunkLength)
    {
        var chunks = TelegramMessageSplitter.Split(markdown, maxLength);
        var result = new List<string>(chunks.Count);
        string? openFence = null;

        foreach (var chunk in chunks)
        {
            var text = openFence is null ? chunk : openFence + "\n" + chunk;
            openFence = FenceOpenAtEnd(text);
            result.Add(openFence is null ? text : text + "\n```");
        }

        return result;
    }

    public static string ToHtml(string markdown)
    {
        var output = new StringBuilder();
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var inCode = false;
        string? language = null;
        var code = new StringBuilder();

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var fence = FenceRegex().Match(line);

            if (inCode)
            {
                if (fence.Success && fence.Groups["lang"].Length == 0)
                {
                    AppendCodeBlock(output, code.ToString(), language);
                    inCode = false;
                    code.Clear();
                    AppendNewLineIfMore(output, i, lines.Length);
                }
                else
                {
                    if (code.Length > 0)
                    {
                        code.Append('\n');
                    }

                    code.Append(line);
                }

                continue;
            }

            if (fence.Success)
            {
                inCode = true;
                language = fence.Groups["lang"].Length > 0 ? fence.Groups["lang"].Value : null;
                continue;
            }

            output.Append(FormatLine(line));
            AppendNewLineIfMore(output, i, lines.Length);
        }

        if (inCode)
        {
            // Unclosed block: show what we have rather than dropping it.
            AppendCodeBlock(output, code.ToString(), language);
        }

        return output.ToString();
    }

    public static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static void AppendNewLineIfMore(StringBuilder output, int index, int count)
    {
        if (index < count - 1)
        {
            output.Append('\n');
        }
    }

    private static void AppendCodeBlock(StringBuilder output, string code, string? language)
    {
        output.Append("<pre>");
        output.Append(language is null ? "<code>" : $"<code class=\"language-{language}\">");
        output.Append(Escape(code));
        output.Append("</code></pre>");
    }

    private static string FormatLine(string line)
    {
        var heading = HeadingRegex().Match(line);
        if (heading.Success)
        {
            return "<b>" + FormatInline(heading.Groups["text"].Value) + "</b>";
        }

        // "* item" would otherwise read as the start of italic text.
        var bullet = BulletRegex().Match(line);
        if (bullet.Success)
        {
            return bullet.Groups["indent"].Value + "• " + FormatInline(bullet.Groups["text"].Value);
        }

        return FormatInline(line);
    }

    private static string FormatInline(string text)
    {
        // Code spans and links are swapped for placeholders first so emphasis rules never touch
        // their contents (a URL with "_" in it must not grow <i> tags).
        var protectedParts = new List<string>();
        string Protect(string html)
        {
            protectedParts.Add(html);
            return "\u0000" + (protectedParts.Count - 1) + "\u0000";
        }

        // A link text may itself hold a code placeholder, so restoring is recursive.
        string Restore(string html) => PlaceholderRegex().Replace(html, m => Restore(protectedParts[int.Parse(m.Groups["n"].Value)]));

        text = text.Replace("\u0000", string.Empty);
        var result = new StringBuilder();
        var last = 0;
        foreach (Match match in InlineCodeRegex().Matches(text))
        {
            result.Append(Escape(text[last..match.Index]));
            result.Append(Protect("<code>" + Escape(match.Groups["code"].Value) + "</code>"));
            last = match.Index + match.Length;
        }

        result.Append(Escape(text[last..]));
        var html = result.ToString();

        html = LinkRegex().Replace(html, m =>
            Protect($"<a href=\"{m.Groups["url"].Value.Replace("\"", "&quot;")}\">{m.Groups["text"].Value}</a>"));

        // After escaping, only our own tags contain "<". No emphasis span may contain one, so a later
        // span can sit inside an earlier one ("**a *b* c**") but can never cross it.
        html = BoldStarRegex().Replace(html, "<b>${t}</b>");
        html = BoldUnderscoreRegex().Replace(html, "<b>${t}</b>");
        html = StrikeRegex().Replace(html, "<s>${t}</s>");
        html = ItalicStarRegex().Replace(html, "<i>${t}</i>");
        html = ItalicUnderscoreRegex().Replace(html, "<i>${t}</i>");

        return Restore(html);
    }

    /// <summary>Returns the opening fence line (e.g. "```python") when the text ends inside a code block.</summary>
    private static string? FenceOpenAtEnd(string text)
    {
        string? open = null;
        foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
        {
            var fence = FenceRegex().Match(line);
            if (!fence.Success)
            {
                continue;
            }

            if (open is null)
            {
                open = line.Trim();
            }
            else if (fence.Groups["lang"].Length == 0)
            {
                open = null;
            }
        }

        return open;
    }

    [GeneratedRegex(@"^\s*```(?<lang>[\w+#.-]*)\s*$")]
    private static partial Regex FenceRegex();

    [GeneratedRegex(@"^\s{0,3}#{1,6}\s+(?<text>.+?)\s*#*\s*$")]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^(?<indent>\s*)[*+-]\s+(?<text>.*)$")]
    private static partial Regex BulletRegex();

    [GeneratedRegex(@"`(?<code>[^`\n]+)`")]
    private static partial Regex InlineCodeRegex();

    [GeneratedRegex(@"\[(?<text>[^\]\n<]+)\]\((?<url>https?://[^\s)<]+)\)")]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"~~(?=\S)(?<t>[^<\n]+?)(?<=\S)~~")]
    private static partial Regex StrikeRegex();

    [GeneratedRegex(@"(?<![*\w])\*(?=[^\s*])(?<t>[^*<\n]+?)(?<=[^\s*])\*(?![*\w])")]
    private static partial Regex ItalicStarRegex();

    [GeneratedRegex(@"(?<![_\w])_(?=[^\s_])(?<t>[^_<\n]+?)(?<=[^\s_])_(?![_\w])")]
    private static partial Regex ItalicUnderscoreRegex();

    [GeneratedRegex(@"\*\*(?=\S)(?<t>[^<\n]+?)(?<=\S)\*\*")]
    private static partial Regex BoldStarRegex();

    [GeneratedRegex(@"(?<!\w)__(?=\S)(?<t>[^<\n]+?)(?<=\S)__(?!\w)")]
    private static partial Regex BoldUnderscoreRegex();

    [GeneratedRegex("\u0000(?<n>\\d+)\u0000")]
    private static partial Regex PlaceholderRegex();
}
