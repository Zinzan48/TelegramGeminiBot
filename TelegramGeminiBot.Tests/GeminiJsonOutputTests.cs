using TelegramGeminiBot.Configuration;
using TelegramGeminiBot.Services;

namespace TelegramGeminiBot.Tests;

public class GeminiJsonOutputTests
{
    [Fact]
    public void ReturnsResponseField()
    {
        const string output = """{"response":"  Hello there  ","stats":{"models":{}}}""";

        Assert.Equal("Hello there", GeminiJsonOutput.ParseResponse(output));
    }

    [Fact]
    public void IgnoresWarningLinesAroundTheObject()
    {
        var output = "Loaded cached credentials.\n{\"response\":\"ok\"}\n";

        Assert.Equal("ok", GeminiJsonOutput.ParseResponse(output));
    }

    [Fact]
    public void ErrorObject_Throws_WithItsMessage()
    {
        const string output = """{"response":"","error":{"type":"QuotaError","message":"Quota exceeded"}}""";

        var ex = Assert.Throws<InvalidOperationException>(() => GeminiJsonOutput.ParseResponse(output));

        Assert.Contains("Quota exceeded", ex.Message);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("{\"stats\":{}}")]
    [InlineData("{\"response\":\"   \"}")]
    [InlineData("{broken")]
    public void MissingOrUnusableResponse_Throws(string output)
    {
        Assert.Throws<InvalidOperationException>(() => GeminiJsonOutput.ParseResponse(output));
    }

    [Theory]
    [InlineData("text")]
    [InlineData("JSON")]
    [InlineData("")]
    public void SupportedOutputFormats_AreAccepted(string format)
    {
        Assert.Null(ProfileSetup.ValidateGeminiSettings(new GeminiOptions { OutputFormat = format }));
    }

    [Theory]
    [InlineData("stream-json")]
    [InlineData("yaml")]
    public void UnsupportedOutputFormats_AreRejected(string format)
    {
        var error = ProfileSetup.ValidateGeminiSettings(new GeminiOptions { OutputFormat = format });

        Assert.NotNull(error);
        Assert.Contains(format, error);
    }

    [Fact]
    public void Antigravity_IgnoresOutputFormat()
    {
        Assert.Null(ProfileSetup.ValidateGeminiSettings(new GeminiOptions { Backend = AiBackend.Antigravity, OutputFormat = "stream-json" }));
    }
}
