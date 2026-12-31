using SlackCalendarBot.Application.Features.ComposeConversationAnswer;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.ComposeConversationAnswer;

public class ConversationAnswerValidatorTests
{
    private const int MaxCharacters = 300;

    private static ConversationFacts Facts(params string[] titles)
    {
        return new()
        {
            MemberMessage = "Vilka händelser har vi närmaste 30 dagar?",
            TodayIsoDate = "2026-12-31",
            Events = titles.Select(title => new ConversationEventFacts
            {
                Title = title,
                WeekdayDate = "måndag 11 jan",
                Time = "kl. 18:00–20:00",
                Place = "Föreningshuset",
                IsoDate = "2027-01-11",
                StartIso = "2027-01-11T18:00",
                EndIso = "2027-01-11T20:00",
                TimeZone = "Europe/Stockholm"
            }).ToList()
        };
    }

    [Fact]
    public void IsAcceptable_WhenTextNamesARealEvent_Accepts_Llm007()
    {
        var facts = Facts("Städdag");
        var text = "Ni har Städdag måndag 11 jan, kl. 18:00–20:00 i Föreningshuset.";

        Assert.True(ConversationAnswerValidator.IsAcceptable(facts, text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenTitleMatchesWithoutExactCase_Accepts_Llm007()
    {
        var facts = Facts("Kollo");
        var text = "KOLLO på fredag.";

        Assert.True(ConversationAnswerValidator.IsAcceptable(facts, text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenTextNamesNoRealEvent_Rejects_Llm007()
    {
        var facts = Facts("Städdag");
        var text = "Ni har Grillkväll måndag 11 jan, kl. 18:00–20:00 i Föreningshuset.";

        Assert.False(ConversationAnswerValidator.IsAcceptable(facts, text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenNoEventsAndTextNamesNothing_Accepts_Llm007()
    {
        var facts = Facts();
        var text = "Inga händelser de närmaste 30 dagarna.";

        Assert.True(ConversationAnswerValidator.IsAcceptable(facts, text, MaxCharacters));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsAcceptable_WhenTextIsEmpty_Rejects_Llm010(string? text)
    {
        Assert.False(ConversationAnswerValidator.IsAcceptable(Facts("Städdag"), text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenTextExceedsMaxCharacters_Rejects_Llm010()
    {
        var text = "Ni har Städdag måndag 11 jan, kl. 18:00–20:00 i Föreningshuset. " + new string('x', MaxCharacters);

        Assert.False(ConversationAnswerValidator.IsAcceptable(Facts("Städdag"), text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenTextEqualsMaxCharacters_Accepts_Llm010()
    {
        var start = "Ni har Städdag måndag 11 jan, kl. 18:00–20:00 i Föreningshuset. ";
        var text = start + new string('x', MaxCharacters - start.Length);
        Assert.Equal(MaxCharacters, text.Length);

        Assert.True(ConversationAnswerValidator.IsAcceptable(Facts("Städdag"), text, MaxCharacters));
    }
}
