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
    public void HelpText_MentionsTheBotAndTheCommands()
    {
        var help = BotCommands.HelpText(BotName);

        Assert.Contains("@my_bot", help);
        Assert.Contains("/reset", help);
        Assert.Contains("/help", help);
    }

    [Fact]
    public void Menu_UsesValidCommandNames()
    {
        Assert.All(BotCommands.Menu, c => Assert.Matches("^[a-z0-9_]{1,32}$", c.Command));
    }
}
