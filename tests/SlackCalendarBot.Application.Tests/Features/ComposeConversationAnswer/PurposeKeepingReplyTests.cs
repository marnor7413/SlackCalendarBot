using SlackCalendarBot.Application.Features.ComposeConversationAnswer;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.ComposeConversationAnswer;

public class PurposeKeepingReplyTests
{
    [Fact]
    public void TextForMarker_WhenSwedishMarker_ReturnsOwnerApprovedSwedishText_Llm009()
    {
        var text = PurposeKeepingReply.TextForMarker(PurposeKeepingReply.SwedishMarker);

        Assert.Equal(PurposeKeepingReply.Swedish, text);
        Assert.Equal(
            "Jag hjälper bara till med föreningens kalender. Fråga gärna om kommande händelser, till exempel: \"Vilka händelser har vi närmaste 30 dagar?\"",
            text);
    }

    [Fact]
    public void TextForMarker_WhenEnglishMarker_ReturnsOwnerApprovedEnglishText_Llm009()
    {
        var text = PurposeKeepingReply.TextForMarker(PurposeKeepingReply.EnglishMarker);

        Assert.Equal(PurposeKeepingReply.English, text);
        Assert.Equal(
            "I only help with the association's calendar. Ask me about upcoming events, for example: \"What events do we have in the next 30 days?\"",
            text);
    }

    [Theory]
    [InlineData("OUT_OF_PURPOSE:GERMAN")]
    [InlineData("out_of_purpose:swedish")]
    [InlineData("  OUT_OF_PURPOSE:SWEDISH extra  ")]
    [InlineData("")]
    [InlineData(null)]
    public void TextForMarker_WhenTextIsNotAMarker_ReturnsNull_Llm009(string? text)
    {
        Assert.Null(PurposeKeepingReply.TextForMarker(text));
    }

    [Fact]
    public void TextForMarker_WhenMarkerHasSurroundingWhitespace_ReturnsFixedText_Llm009()
    {
        var text = PurposeKeepingReply.TextForMarker($"  {PurposeKeepingReply.SwedishMarker}  ");

        Assert.Equal(PurposeKeepingReply.Swedish, text);
    }
}
