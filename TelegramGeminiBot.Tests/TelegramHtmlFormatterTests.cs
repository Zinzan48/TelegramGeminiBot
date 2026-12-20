using TelegramGeminiBot.Services;

namespace TelegramGeminiBot.Tests;

public class TelegramHtmlFormatterTests
{
    [Theory]
    [InlineData("**bold**", "<b>bold</b>")]
    [InlineData("__bold__", "<b>bold</b>")]
    [InlineData("*italic*", "<i>italic</i>")]
    [InlineData("_italic_", "<i>italic</i>")]
    [InlineData("~~gone~~", "<s>gone</s>")]
    [InlineData("use `x < y`", "use <code>x &lt; y</code>")]
    [InlineData("[docs](https://example.com/a_b?x=1&y=2)", "<a href=\"https://example.com/a_b?x=1&amp;y=2\">docs</a>")]
    [InlineData("## Title", "<b>Title</b>")]
    [InlineData("**a *b* c**", "<b>a <i>b</i> c</b>")]
    public void ConvertsCommonMarkdown(string markdown, string expected)
    {
        Assert.Equal(expected, TelegramHtmlFormatter.ToHtml(markdown));
    }

    [Fact]
    public void EscapesHtmlInPlainText()
    {
        Assert.Equal("a &lt;b&gt; &amp; c", TelegramHtmlFormatter.ToHtml("a <b> & c"));
    }

    [Theory]
    [InlineData("snake_case_name")]
    [InlineData("2 * 3 * 4")]
    [InlineData("**unclosed")]
    [InlineData("file_name.txt and other_file")]
    public void LeavesAmbiguousMarkersAlone(string markdown)
    {
        Assert.Equal(TelegramHtmlFormatter.Escape(markdown), TelegramHtmlFormatter.ToHtml(markdown));
    }

    [Fact]
    public void NonHttpLinks_AreNotTurnedIntoAnchors()
    {
        Assert.DoesNotContain("<a ", TelegramHtmlFormatter.ToHtml("[click](javascript:alert(1))"));
    }

    [Fact]
    public void BulletStars_AreNotItalic()
    {
        Assert.Equal("• first\n• second *x*", TelegramHtmlFormatter.ToHtml("* first\n- second *x*").Replace("<i>x</i>", "*x*"));
    }

    [Fact]
    public void CodeBlocks_KeepTheirContentVerbatim()
    {
        var html = TelegramHtmlFormatter.ToHtml("Before\n```python\nif a < b and **c**:\n    print(a)\n```\nAfter");

        Assert.Equal("Before\n<pre><code class=\"language-python\">if a &lt; b and **c**:\n    print(a)</code></pre>\nAfter", html);
    }

    [Fact]
    public void UnclosedCodeBlock_IsStillShown()
    {
        Assert.Equal("<pre><code>x = 1</code></pre>", TelegramHtmlFormatter.ToHtml("```\nx = 1"));
    }

    [Fact]
    public void UrlsWithUnderscores_DoNotGetItalicTags()
    {
        var html = TelegramHtmlFormatter.ToHtml("see [a](https://x.com/a_b_c) and _this_");

        Assert.Equal("see <a href=\"https://x.com/a_b_c\">a</a> and <i>this</i>", html);
    }

    [Fact]
    public void CodeInsideLinkText_IsRestored()
    {
        Assert.Equal("<a href=\"https://x.com\"><code>run</code></a>", TelegramHtmlFormatter.ToHtml("[`run`](https://x.com)"));
    }

    [Fact]
    public void SplitMarkdown_ClosesAndReopensACodeBlockCutInTwo()
    {
        var code = string.Join('\n', Enumerable.Range(0, 40).Select(i => $"line {i:00} of the code"));
        var markdown = "Intro\n```csharp\n" + code + "\n```\nOutro";

        var chunks = TelegramHtmlFormatter.SplitMarkdown(markdown, maxLength: 300);

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, chunk =>
        {
            var fences = chunk.Split('\n').Count(l => l.TrimStart().StartsWith("```", StringComparison.Ordinal));
            Assert.True(fences % 2 == 0, $"Unbalanced fences in chunk:\n{chunk}");
        });
        Assert.All(chunks.Skip(1).Take(chunks.Count - 2), chunk => Assert.StartsWith("```csharp\n", chunk));
        Assert.Contains("line 39 of the code", string.Join('\n', chunks));
    }

    [Fact]
    public void SplitMarkdown_ShortTextIsOneChunk()
    {
        Assert.Equal(["hello **world**"], TelegramHtmlFormatter.SplitMarkdown("hello **world**"));
    }
}
