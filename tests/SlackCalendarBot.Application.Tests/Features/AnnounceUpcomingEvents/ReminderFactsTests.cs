using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Domain.Events;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.AnnounceUpcomingEvents;

public class ReminderFactsTests
{
    private static CalendarEvent CreateEvent(DateOnly? deadline = null, string? location = "Föreningshuset", TimeOnly? startTime = null, TimeOnly? endTime = null)
    {
        return new CalendarEvent
        {
            Id = "e1",
            Summary = "Städdag",
            Created = new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero),
            Status = EventStatus.Confirmed,
            Start = new EventTime { Date = new DateOnly(2027, 1, 11), Time = startTime, TimeZone = startTime.HasValue ? "Europe/Stockholm" : null },
            End = new EventTime { Date = new DateOnly(2027, 1, 11), Time = startTime.HasValue ? endTime : null, TimeZone = startTime.HasValue ? "Europe/Stockholm" : null },
            Location = location,
            RegistrationDeadline = deadline
        };
    }

    [Fact]
    public void Create_WhenTimeHasStartAndEnd_UsesFullRange_Ann012()
    {
        var facts = ReminderFacts.Create(CreateEvent(startTime: new TimeOnly(18, 0), endTime: new TimeOnly(20, 0)), ReminderType.SevenDays);

        Assert.Equal("Städdag", facts.Title);
        Assert.Equal("måndag 11 jan", facts.WeekdayDate);
        Assert.Equal("kl. 18:00–20:00", facts.Time);
        Assert.Equal("Föreningshuset", facts.Place);
    }

    [Fact]
    public void Create_WhenAllDayEvent_UsesNoTimeOrPlace_Ann012()
    {
        var facts = ReminderFacts.Create(CreateEvent(location: null, startTime: null, endTime: null), ReminderType.DayBefore);

        Assert.Equal("måndag 11 jan", facts.WeekdayDate);
        Assert.Null(facts.Time);
        Assert.Null(facts.Place);
    }

    [Fact]
    public void Create_WhenStartWithoutEndTime_UsesStartOnly_Ann012()
    {
        var facts = ReminderFacts.Create(CreateEvent(startTime: new TimeOnly(18, 30), endTime: null), ReminderType.Late);

        Assert.Equal("kl. 18:30", facts.Time);
    }

    [Theory]
    [InlineData(ReminderType.RegistrationSevenDays)]
    [InlineData(ReminderType.RegistrationDeadline)]
    public void Create_WhenRegistrationReminder_UsesDeadlineDate_Ann006(ReminderType type)
    {
        var facts = ReminderFacts.Create(CreateEvent(deadline: new DateOnly(2027, 1, 18)), type);

        Assert.Equal("måndag 18 jan", facts.WeekdayDate);
        Assert.Null(facts.Time);
        Assert.Null(facts.Place);
    }

    [Fact]
    public void Create_WhenRegistrationReminderWithoutDeadline_Throws()
    {
        var @event = CreateEvent(deadline: null);

        var exception = Assert.Throws<ArgumentException>(() => ReminderFacts.Create(@event, ReminderType.RegistrationSevenDays));
        Assert.Contains("registration deadline", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
