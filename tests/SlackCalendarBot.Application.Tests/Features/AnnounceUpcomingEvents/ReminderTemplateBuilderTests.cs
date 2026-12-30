using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Domain.Events;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.AnnounceUpcomingEvents;

public class ReminderTemplateBuilderTests
{
    private static ReminderFacts FactsFor(ReminderType type, CalendarEvent? @event = null)
    {
        @event ??= new CalendarEvent
        {
            Id = "e1",
            Summary = "Städdag",
            Created = new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero),
            Status = EventStatus.Confirmed,
            Start = new EventTime { Date = new DateOnly(2027, 1, 11), Time = new TimeOnly(18, 0), TimeZone = "Europe/Stockholm" },
            End = new EventTime { Date = new DateOnly(2027, 1, 11), Time = new TimeOnly(20, 0), TimeZone = "Europe/Stockholm" },
            Location = "Föreningshuset"
        };

        return ReminderFacts.Create(@event, type);
    }

    private static CalendarEvent AllDayEvent()
    {
        return new CalendarEvent
        {
            Id = "e1",
            Summary = "Städdag",
            Created = new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero),
            Status = EventStatus.Confirmed,
            Start = new EventTime { Date = new DateOnly(2027, 1, 11) },
            End = new EventTime { Date = new DateOnly(2027, 1, 11) }
        };
    }

    [Fact]
    public void Build_WhenSevenDaysWithTimeAndPlace_UsesApprovedTemplate_Ann012()
    {
        var text = ReminderTemplateBuilder.Build(FactsFor(ReminderType.SevenDays));

        Assert.Equal("Påminnelse: Städdag om sju dagar — måndag 11 jan, kl. 18:00–20:00, Föreningshuset", text);
    }

    [Fact]
    public void Build_WhenDayBeforeWithTimeAndPlace_UsesApprovedTemplate_Ann012()
    {
        var text = ReminderTemplateBuilder.Build(FactsFor(ReminderType.DayBefore));

        Assert.Equal("Påminnelse: Städdag imorgon — måndag 11 jan, kl. 18:00–20:00, Föreningshuset", text);
    }

    [Fact]
    public void Build_WhenLateSameDayWithTimeAndPlace_UsesApprovedTemplate_Ann012()
    {
        var text = ReminderTemplateBuilder.Build(FactsFor(ReminderType.Late));

        Assert.Equal("Påminnelse: Städdag i dag — måndag 11 jan, kl. 18:00–20:00, Föreningshuset", text);
    }

    [Fact]
    public void Build_WhenOneHour_UsesStartOnlyNoPlace_Ann012()
    {
        var text = ReminderTemplateBuilder.Build(FactsFor(ReminderType.OneHour));

        Assert.Equal("Påminnelse: Städdag om en timme — måndag 11 jan, kl. 18:00", text);
    }

    [Fact]
    public void Build_WhenAllDayEvent_OmitsTimeAndPlace_Ann012()
    {
        var facts = ReminderFacts.Create(AllDayEvent(), ReminderType.Late);

        Assert.Equal("Påminnelse: Städdag i dag — måndag 11 jan", ReminderTemplateBuilder.Build(facts));
    }

    [Fact]
    public void Build_WhenRegistrationSevenDays_UsesApprovedTemplate_Ann008()
    {
        var @event = new CalendarEvent
        {
            Id = "e1",
            Summary = "Städdag",
            Created = new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero),
            Status = EventStatus.Confirmed,
            Start = new EventTime { Date = new DateOnly(2027, 1, 25), Time = new TimeOnly(18, 0), TimeZone = "Europe/Stockholm" },
            End = new EventTime { Date = new DateOnly(2027, 1, 25), Time = new TimeOnly(20, 0), TimeZone = "Europe/Stockholm" },
            RegistrationDeadline = new DateOnly(2027, 1, 11)
        };

        var text = ReminderTemplateBuilder.Build(ReminderFacts.Create(@event, ReminderType.RegistrationSevenDays));

        Assert.Equal("Påminnelse: anmäl dig till Städdag — sista dag måndag 11 jan", text);
    }

    [Fact]
    public void Build_WhenRegistrationDeadline_UsesApprovedTemplate_Ann008()
    {
        var text = ReminderTemplateBuilder.Build(FactsFor(ReminderType.RegistrationDeadline, AllDayEvent() with { RegistrationDeadline = new DateOnly(2027, 1, 11) }));

        Assert.Equal("Påminnelse: sista dagen att anmäla sig till Städdag — måndag 11 jan", text);
    }
}
