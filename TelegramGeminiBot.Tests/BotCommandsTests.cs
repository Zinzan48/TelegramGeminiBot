using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramGeminiBot.Services;

namespace TelegramGeminiBot.Tests;

public class BotCommandsTests
{
    private const string BotName = "my_bot";

    private static BotCommandKind Parse(string text, int commandLength)
    {
        var message = new Message
        {
            Chat = new Chat { Id = 1, Type = ChatType.Private },
            Text = text,
            Entities = commandLength > 0 ? [new MessageEntity { Type = MessageEntityType.BotCommand, Offset = 0, Length = commandLength }] : null
        };
        return BotCommands.Parse(message, text, BotName);
    }

    [Theory]
    [InlineData("/start", BotCommandKind.Start)]
    [InlineData("/help", BotCommandKind.Help)]
    [InlineData("/reset", BotCommandKind.Reset)]
    [InlineData("/RESET", BotCommandKind.Reset)]
    [InlineData("/privacy", BotCommandKind.Privacy)]
    [InlineData("/ask", BotCommandKind.Other)]
    public void RecognisesLeadingCommand(string text, BotCommandKind expected)
    {
        Assert.Equal(expected, Parse(text, text.Length));
    }

    [Fact]
    public void CommandAddressedToThisBot_IsRecognised()
    {
        Assert.Equal(BotCommandKind.Reset, Parse("/reset@My_Bot", "/reset@My_Bot".Length));
    }

    [Fact]
    public void CommandAddressedToAnotherBot_IsNotOurs()
    {
        Assert.Equal(BotCommandKind.Other, Parse("/reset@other_bot", "/reset@other_bot".Length));
    }

    [Fact]
    public void TextAfterTheCommand_DoesNotChangeTheCommand()
    {
        Assert.Equal(BotCommandKind.Help, Parse("/help me please", 5));
    }

    [Fact]
    public void PlainTextOrCommandInTheMiddle_IsNotACommand()
    {
        Assert.Equal(BotCommandKind.None, Parse("please /reset", 0));
        Assert.Equal(BotCommandKind.None, Parse("hello", 0));
    }

    [Fact]
    public void HelpText_MentionsTheBotTheCommandsAndWhereMessagesGo()
    {
        var help = BotCommands.HelpText(BotName, historyEnabled: true);

        Assert.Contains("@my_bot", help);
        Assert.Contains("/reset", help);
        Assert.Contains("/privacy", help);
        Assert.Contains("/help", help);
        Assert.Contains("Google's AI service", help);
        Assert.Contains("stored", help);
    }

    [Fact]
    public void WithHistoryOff_HelpAndMenuDropReset_AndSayNothingIsStored()
    {
        var help = BotCommands.HelpText(BotName, historyEnabled: false);

        Assert.DoesNotContain("/reset", help);
        Assert.Contains("Nothing is stored", help);
        Assert.DoesNotContain(BotCommands.Menu(historyEnabled: false), c => c.Command == "reset");
    }

    [Fact]
    public void PrivacyText_LinksThePolicyWhenSet()
    {
        var text = BotCommands.PrivacyText("https://example.com/privacy", historyEnabled: true);

        Assert.Contains("Privacy policy: https://example.com/privacy", text);
        Assert.Contains("Google's AI service", text);
        Assert.Contains("/reset", text);
    }

    [Fact]
    public void PrivacyText_SaysWhenNoPolicyIsPublished()
    {
        var text = BotCommands.PrivacyText("", historyEnabled: false);

        Assert.Contains("has not published a privacy policy", text);
        Assert.DoesNotContain("/reset", text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Menu_UsesValidCommandNames(bool historyEnabled)
    {
        Assert.All(BotCommands.Menu(historyEnabled), c => Assert.Matches("^[a-z0-9_]{1,32}$", c.Command));
    }

    [Theory]
    [InlineData("https://example.com/privacy", true)]
    [InlineData("", true)]
    [InlineData("example.com/privacy", false)]
    [InlineData("javascript:alert(1)", false)]
    public void PrivacyPolicyUrl_MustBeHttpWhenSet(string url, bool valid)
    {
        var results = new TelegramGeminiBot.Configuration.BotOptions { Token = "t", PrivacyPolicyUrl = url }
            .Validate(new System.ComponentModel.DataAnnotations.ValidationContext(new object()));

        Assert.Equal(valid, !results.Any());
    }
}
