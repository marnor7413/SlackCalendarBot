using SlackCalendarBot.Application.Features.ComposeConversationAnswer;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.ComposeConversationAnswer;

public sealed class NotUnderstoodReplyTests
{
    [Fact]
    public void TextForMarker_WhenSwedishMarker_ReturnsOwnerApprovedSwedishText_Slk008_Llm001()
    {
        var text = NotUnderstoodReply.TextForMarker(NotUnderstoodReply.SwedishMarker);

        Assert.Equal(NotUnderstoodReply.Swedish, text);
        Assert.Equal(
            "Nu fattade jag inte riktigt frågan. Jag hjälper till med föreningens kalender. Fråga gärna om kommande händelser, till exempel: \"Vilka händelser har vi närmaste 30 dagar?\"",
            text);
    }

    [Fact]
    public void TextForMarker_WhenEnglishMarker_ReturnsOwnerApprovedEnglishText_Slk008_Llm001()
    {
        var text = NotUnderstoodReply.TextForMarker(NotUnderstoodReply.EnglishMarker);

        Assert.Equal(NotUnderstoodReply.English, text);
        Assert.Equal(
            "I didn't quite understand that question. I help with the association's calendar. Ask me about upcoming events, for example: \"What events do we have in the next 30 days?\"",
            text);
    }

    [Theory]
    [InlineData("NOT_UNDERSTOOD:GERMAN")]
    [InlineData("not_understood:swedish")]
    [InlineData("  NOT_UNDERSTOOD:SWEDISH extra  ")]
    [InlineData("")]
    [InlineData(null)]
    public void TextForMarker_WhenTextIsNotAMarker_ReturnsNull_Slk008(string? text)
    {
        Assert.Null(NotUnderstoodReply.TextForMarker(text));
    }

    [Fact]
    public void TextForMarker_WhenMarkerHasSurroundingWhitespace_ReturnsFixedText_Slk008()
    {
        var text = NotUnderstoodReply.TextForMarker($"  {NotUnderstoodReply.SwedishMarker}  ");

        Assert.Equal(NotUnderstoodReply.Swedish, text);
    }
}
