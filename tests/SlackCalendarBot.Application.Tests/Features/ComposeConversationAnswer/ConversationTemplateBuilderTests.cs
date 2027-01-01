using SlackCalendarBot.Application.Features.ComposeConversationAnswer;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.ComposeConversationAnswer;

public class ConversationTemplateBuilderTests
{
    private static ConversationEventFacts Event(string title, string? time = "kl. 18:00–20:00", string? place = "Föreningshuset")
    {
        return new()
        {
            Title = title,
            WeekdayDate = "måndag 11 jan",
            Time = time,
            Place = place,
            IsoDate = "2027-01-11",
            StartIso = "2027-01-11T18:00",
            EndIso = "2027-01-11T20:00",
            TimeZone = "Europe/Stockholm"
        };
    }

    [Fact]
    public void Build_WhenTimedEventWithTimeAndPlace_ListsSwedishAnswer_Llm011()
    {
        var facts = Facts(Event("Städdag"));
        var text = ConversationTemplateBuilder.Build(facts);

        Assert.Equal("Kommande händelser:\nStäddag — måndag 11 jan, kl. 18:00–20:00, Föreningshuset", text);
    }

    [Fact]
    public void Build_WhenEventHasDescription_ListsItsDescription_Llm013()
    {
        var @event = Event("Städdag") with { Description = "Medbring egen städutrustning." };
        var facts = Facts(@event);
        var text = ConversationTemplateBuilder.Build(facts);

        Assert.Equal("Kommande händelser:\nStäddag — måndag 11 jan, kl. 18:00–20:00, Föreningshuset, beskrivning: Medbring egen städutrustning.", text);
    }

    [Fact]
    public void Build_WhenEventWithoutPlace_OmitsPlace_Llm011()
    {
        var facts = Facts(Event("Kollo", place: null));
        var text = ConversationTemplateBuilder.Build(facts);

        Assert.Equal("Kommande händelser:\nKollo — måndag 11 jan, kl. 18:00–20:00", text);
    }

    [Fact]
    public void Build_WhenAllDayEvent_OmitsTime_Llm011()
    {
        var facts = Facts(Event("Städdag", time: null));
        var text = ConversationTemplateBuilder.Build(facts);

        Assert.Equal("Kommande händelser:\nStäddag — måndag 11 jan, Föreningshuset", text);
    }

    [Fact]
    public void Build_WhenSeveralEvents_ListsThemInOrder_Llm011()
    {
        var facts = Facts(Event("Städdag"), Event("Fest", time: null, place: null));
        var text = ConversationTemplateBuilder.Build(facts);

        Assert.Equal("Kommande händelser:\nStäddag — måndag 11 jan, kl. 18:00–20:00, Föreningshuset\nFest — måndag 11 jan", text);
    }

    [Fact]
    public void Build_WhenNoEvents_SaysThereAreNone_Llm011()
    {
        var facts = Facts();
        var text = ConversationTemplateBuilder.Build(facts);

        Assert.Equal("Vi har inga kommande händelser just nu.", text);
    }

    private static ConversationFacts Facts(params ConversationEventFacts[] @events)
    {
        return new()
        {
            MemberMessage = "Vilka händelser har vi närmaste 30 dagar?",
            TodayIsoDate = "2026-12-31",
            Events = @events
        };
    }
}
