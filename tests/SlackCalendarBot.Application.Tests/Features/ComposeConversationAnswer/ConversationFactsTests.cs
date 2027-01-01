using SlackCalendarBot.Application.Features.ComposeConversationAnswer;
using SlackCalendarBot.Domain.Events;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.ComposeConversationAnswer;

public class ConversationFactsTests
{
    private static DateOnly Today { get; } = new(2026, 12, 31);

    private static CalendarEvent TimedEvent(TimeOnly? endTime = null)
    {
        return new()
        {
            Id = "e1",
            Summary = "Städdag",
            Created = new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero),
            Status = EventStatus.Confirmed,
            Start = new EventTime { Date = new DateOnly(2027, 1, 11), Time = new TimeOnly(18, 0), TimeZone = "Europe/Stockholm" },
            End = new EventTime { Date = new DateOnly(2027, 1, 11), Time = endTime, TimeZone = endTime is not null ? "Europe/Stockholm" : null },
            Location = "Föreningshuset"
        };
    }

    private static CalendarEvent AllDayEvent()
    {
        return new()
        {
            Id = "e1",
            Summary = "Städdag",
            Created = new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero),
            Status = EventStatus.Confirmed,
            Start = new EventTime { Date = new DateOnly(2027, 1, 11) },
            End = new EventTime { Date = new DateOnly(2027, 1, 11) },
            Location = "Föreningshuset"
        };
    }

    [Fact]
    public void Create_WhenTimedEventWithEnd_HasSwedishTextAndIsoDates_Llm005()
    {
        var facts = ConversationFacts.Create("Vilka händelser har vi?", Today, new[] { TimedEvent(new TimeOnly(20, 0)) });

        var @event = facts.Events[0];
        Assert.Equal("Städdag", @event.Title);
        Assert.Equal("måndag 11 jan", @event.WeekdayDate);
        Assert.Equal("kl. 18:00–20:00", @event.Time);
        Assert.Equal("Föreningshuset", @event.Place);
        Assert.Equal("2027-01-11", @event.IsoDate);
        Assert.Equal("2027-01-11T18:00", @event.StartIso);
        Assert.Equal("2027-01-11T20:00", @event.EndIso);
        Assert.Equal("Europe/Stockholm", @event.TimeZone);
        Assert.Null(@event.Description);
    }

    [Fact]
    public void Create_WhenEventHasDescription_MapsDescriptionToFacts_Llm007()
    {
        var @event = TimedEvent()
            with
        {
            Description = "Medbring egen städutrustning."
        };

        var facts = ConversationFacts.Create("Har någon av dem en beskrivning?", Today, new[] { @event });

        Assert.Equal("Medbring egen städutrustning.", facts.Events[0].Description);
    }

    [Fact]
    public void Create_WhenTimedEventWithoutEnd_HasStartIsoAndNullEndIso_Llm005()
    {
        var facts = ConversationFacts.Create("Någon gång i veckan?", Today, new[] { TimedEvent() });

        var @event = facts.Events[0];
        Assert.Equal("kl. 18:00", @event.Time);
        Assert.Equal("2027-01-11T18:00", @event.StartIso);
        Assert.Null(@event.EndIso);
    }

    [Fact]
    public void Create_WhenAllDayEvent_HasNoTimeOrTimeZone_Llm005()
    {
        var facts = ConversationFacts.Create("Finns det något i veckan?", Today, new[] { AllDayEvent() });

        var @event = facts.Events[0];
        Assert.Null(@event.Time);
        Assert.Null(@event.StartIso);
        Assert.Null(@event.EndIso);
        Assert.Null(@event.TimeZone);
    }

    [Fact]
    public void Create_WhenNoEvents_HasEmptyEventList()
    {
        var facts = ConversationFacts.Create("Vilka händelser har vi närmaste 30 dagar?", Today, []);

        Assert.Empty(facts.Events);
    }

    [Fact]
    public void Create_WhenCreated_SetsMemberMessageAndTodayIsoDate_Llm005()
    {
        var facts = ConversationFacts.Create("Vilka händelser har vi närmaste 30 dagar?", Today, new List<CalendarEvent>());

        Assert.Equal("Vilka händelser har vi närmaste 30 dagar?", facts.MemberMessage);
        Assert.Equal("2026-12-31", facts.TodayIsoDate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WhenMemberMessageIsMissing_Throws_ArgumentException(string? memberMessage)
    {
        Assert.Throws<ArgumentException>(nameof(memberMessage), () => ConversationFacts.Create(memberMessage, Today, []));
    }
}
