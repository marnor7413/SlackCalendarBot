using System.Globalization;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Domain.Events;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.AnnounceUpcomingEvents;

public class AnnounceUpcomingEventsTests
{
    private readonly AnnounceUpcomingEventsService _service = new();

    private CalendarEvent CreateEvent(string id, string summary, DateOnly date, TimeOnly? time, DateTimeOffset created, EventStatus status = EventStatus.Confirmed, DateOnly? deadline = null)
    {
        return new CalendarEvent
        {
            Id = id,
            Summary = summary,
            Created = created,
            Status = status,
            Start = new EventTime { Date = date, Time = time, TimeZone = "Europe/Stockholm" },
            End = new EventTime { Date = date, Time = time.HasValue ? time.Value.AddHours(1) : null, TimeZone = "Europe/Stockholm" },
            RegistrationDeadline = deadline,
            Location = null,
            Description = null
        };
    }

    private DateTimeOffset StockholmNow(int year, int month, int day, int hour, int minute)
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById("Europe/Stockholm");
        var local = new DateTime(year, month, day, hour, minute, 0);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, tz), TimeSpan.Zero).ToOffset(tz.GetUtcOffset(local));
    }

    [Fact]
    public void SevenDays_DueAt0900OnDMinus7()
    {
        var now = StockholmNow(2027, 4, 1, 9, 0);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), null, now.AddDays(-10));

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, new List<SentReminderDto>());
        var result = _service.Execute(request);

        Assert.Single(result.RemindersToSend);
        Assert.Equal(ReminderType.SevenDays, result.RemindersToSend[0].Type);
        Assert.Equal("Om en vecka", result.RemindersToSend[0].Message);
    }

    [Fact]
    public void SevenDays_NotDueBefore0900()
    {
        var now = StockholmNow(2027, 4, 1, 8, 59);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), null, now.AddDays(-10));

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, new List<SentReminderDto>());
        var result = _service.Execute(request);

        Assert.Empty(result.RemindersToSend);
    }

    [Fact]
    public void DayBefore_DueAt0900OnDMinus1()
    {
        var now = StockholmNow(2027, 4, 7, 9, 0);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), null, now.AddDays(-10));

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, new List<SentReminderDto>());
        var result = _service.Execute(request);

        Assert.Single(result.RemindersToSend);
        Assert.Equal(ReminderType.DayBefore, result.RemindersToSend[0].Type);
        Assert.Equal("I morgon", result.RemindersToSend[0].Message);
    }

    [Fact]
    public void OneHour_DueWhenLessAndEqual60MinLeft()
    {
        var now = StockholmNow(2027, 4, 8, 9, 0);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), new TimeOnly(10, 0), now.AddDays(-10));

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, new List<SentReminderDto>());
        var result = _service.Execute(request);

        Assert.Single(result.RemindersToSend);
        Assert.Equal(ReminderType.OneHour, result.RemindersToSend[0].Type);
        Assert.Equal("Om en stund", result.RemindersToSend[0].Message);
    }

    [Fact]
    public void OneHour_NotDueWhenMoreThan60MinLeft()
    {
        var now = StockholmNow(2027, 4, 8, 8, 59);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), new TimeOnly(10, 0), now.AddDays(-10));

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, new List<SentReminderDto>());
        var result = _service.Execute(request);

        Assert.Empty(result.RemindersToSend);
    }

    [Fact]
    public void OneHour_NotDueForAllDayEvent()
    {
        var now = StockholmNow(2027, 4, 8, 9, 0);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), null, now.AddDays(-10));

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, new List<SentReminderDto>());
        var result = _service.Execute(request);

        Assert.DoesNotContain(result.RemindersToSend, r => r.Type == ReminderType.OneHour);
    }

    [Fact]
    public void OneHour_SkippedIfAnnouncedLessThenTwoHoursEarlier()
    {
        var now = StockholmNow(2027, 4, 8, 9, 0);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), new TimeOnly(10, 0), now.AddDays(-10));

        var history = new List<SentReminderDto>
        {
            new("e1", "Event", "2027-04-08 10:00", ReminderType.DayBefore, now.AddHours(-1))
        };

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, history);
        var result = _service.Execute(request);

        Assert.Empty(result.RemindersToSend);
    }

    [Fact]
    public void Late_DueForEventCreatedYesterday()
    {
        var now = StockholmNow(2027, 4, 4, 9, 0); // D-4
        var created = now.AddDays(-1);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), null, created);

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, new List<SentReminderDto>());
        var result = _service.Execute(request);

        Assert.Single(result.RemindersToSend);
        Assert.Equal(ReminderType.Late, result.RemindersToSend[0].Type);
        Assert.Equal("Om 4 dagar", result.RemindersToSend[0].Message);
    }

    [Fact]
    public void Late_NotDueForEventCreatedTodayAfter0900()
    {
        var now = StockholmNow(2027, 4, 4, 11, 0); // D-4
        var created = now.AddMinutes(-30); // Created today at 10:30
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), null, created);

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, new List<SentReminderDto>());
        var result = _service.Execute(request);

        Assert.Empty(result.RemindersToSend);
    }

    [Fact]
    public void Late_DueOnDayD_At0900()
    {
        var now = StockholmNow(2027, 4, 8, 9, 0);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), null, now.AddDays(-1));

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, new List<SentReminderDto>());
        var result = _service.Execute(request);

        Assert.Single(result.RemindersToSend);
        Assert.Equal(ReminderType.Late, result.RemindersToSend[0].Type);
        Assert.Equal("I dag", result.RemindersToSend[0].Message);
    }

    [Fact]
    public void Late_DueOnDayD_ImmediatelyIfTimedEventStartsEarly()
    {
        var now = StockholmNow(2027, 4, 8, 7, 0);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), new TimeOnly(8, 0), now.AddDays(-1));

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, new List<SentReminderDto>());
        var result = _service.Execute(request);

        Assert.Single(result.RemindersToSend);
        Assert.Equal(ReminderType.OneHour, result.RemindersToSend[0].Type);
        Assert.Equal("Om en stund", result.RemindersToSend[0].Message);
    }

    [Fact]
    public void CancelledEvent_IsIgnored()
    {
        var now = StockholmNow(2027, 4, 8, 9, 0);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 8), null, now.AddDays(-1), EventStatus.Cancelled);

        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, new List<SentReminderDto>());
        var result = _service.Execute(request);

        Assert.Empty(result.RemindersToSend);
    }

    private AnnounceUpcomingEventsResponse Execute(DateTimeOffset now, CalendarEvent @event, IReadOnlyList<SentReminderDto>? history = null)
    {
        var request = new AnnounceUpcomingEventsRequest(new[] { @event }, now, history ?? new List<SentReminderDto>());
        return _service.Execute(request);
    }

    // Event 2027-04-24, registration deadline 2027-04-15, so the event itself gets no
    // reminder on 2027-04-08 (D-7 of the deadline) or 2027-04-15 (the deadline day).
    private CalendarEvent EventWithDeadline(string id, DateTimeOffset created)
    {
        return CreateEvent(id, "Event", new DateOnly(2027, 4, 24), null, created, deadline: new DateOnly(2027, 4, 15));
    }

    [Fact]
    public void RegistrationSevenDays_DueAt0900OnDMinus7_ANN008()
    {
        var now = StockholmNow(2027, 4, 8, 9, 0);
        var @event = EventWithDeadline("e1", now.AddDays(-10));

        var result = Execute(now, @event);

        Assert.Single(result.RemindersToSend);
        Assert.Equal(ReminderType.RegistrationSevenDays, result.RemindersToSend[0].Type);
        Assert.Equal("2027-04-15", result.RemindersToSend[0].StartAsText);
        Assert.Equal("Anmälan senast om sju dagar", result.RemindersToSend[0].Message);
    }

    [Fact]
    public void RegistrationDeadline_DueAt0900OnDeadlineDay_ANN008()
    {
        var now = StockholmNow(2027, 4, 15, 9, 0);
        var @event = EventWithDeadline("e1", now.AddDays(-10));

        var result = Execute(now, @event);

        Assert.Single(result.RemindersToSend);
        Assert.Equal(ReminderType.RegistrationDeadline, result.RemindersToSend[0].Type);
        Assert.Equal("2027-04-15", result.RemindersToSend[0].StartAsText);
        Assert.Equal("Anmälan senast i dag", result.RemindersToSend[0].Message);
    }

    [Fact]
    public void Registration_NotDueBefore0900OnDueDay_ANN008()
    {
        var now = StockholmNow(2027, 4, 8, 8, 59);
        var @event = EventWithDeadline("e1", now.AddDays(-10));

        var result = Execute(now, @event);

        Assert.Empty(result.RemindersToSend);
    }

    [Fact]
    public void Registration_NotDueOnNonDueDays_ANN008()
    {
        var @event = EventWithDeadline("e1", StockholmNow(2027, 4, 8, 9, 0).AddDays(-10));

        var theDayAfterDMinus7 = Execute(StockholmNow(2027, 4, 9, 9, 0), @event);
        var theDayAfterTheDeadline = Execute(StockholmNow(2027, 4, 16, 9, 0), @event);
        var theDayBeforeDMinus7 = Execute(StockholmNow(2027, 4, 7, 9, 0), @event);

        Assert.Empty(theDayAfterDMinus7.RemindersToSend);
        Assert.Empty(theDayAfterTheDeadline.RemindersToSend);
        Assert.Empty(theDayBeforeDMinus7.RemindersToSend);
    }

    [Fact]
    public void Registration_SevenDaysNotResentOnSecondRun_ANN004()
    {
        var now = StockholmNow(2027, 4, 8, 10, 0);
        var @event = EventWithDeadline("e1", now.AddDays(-10));

        var history = new List<SentReminderDto>
        {
            new("e1", "Event", "2027-04-15", ReminderType.RegistrationSevenDays, now.AddMinutes(-1))
        };

        var result = Execute(now, @event, history);

        Assert.Empty(result.RemindersToSend);
    }

    [Fact]
    public void Registration_DeadlineDayStillDueAfterSevenDaysSent_ANN004()
    {
        var now = StockholmNow(2027, 4, 15, 9, 0);
        var @event = EventWithDeadline("e1", now.AddDays(-10));

        var history = new List<SentReminderDto>
        {
            new("e1", "Event", "2027-04-15", ReminderType.RegistrationSevenDays, now.AddDays(-7))
        };

        var result = Execute(now, @event, history);

        Assert.Single(result.RemindersToSend);
        Assert.Equal(ReminderType.RegistrationDeadline, result.RemindersToSend[0].Type);
    }

    [Fact]
    public void Registration_NotResentAfterBothDueDaysSent_ANN004()
    {
        var now = StockholmNow(2027, 4, 15, 12, 0);
        var @event = EventWithDeadline("e1", now.AddDays(-10));

        var history = new List<SentReminderDto>
        {
            new("e1", "Event", "2027-04-15", ReminderType.RegistrationSevenDays, now.AddDays(-7)),
            new("e1", "Event", "2027-04-15", ReminderType.RegistrationDeadline, now.AddMinutes(-1))
        };

        var result = Execute(now, @event, history);

        Assert.Empty(result.RemindersToSend);
    }

    [Fact]
    public void Registration_MovedDeadlineGetsNewReminders_ANN005()
    {
        var now = StockholmNow(2027, 4, 8, 9, 0);
        var @event = EventWithDeadline("e1", now.AddDays(-10)); // deadline moved from 2027-04-12 to 2027-04-15

        var history = new List<SentReminderDto>
        {
            new("e1", "Event", "2027-04-12", ReminderType.RegistrationSevenDays, now.AddDays(-3))
        };

        var result = Execute(now, @event, history);

        Assert.Single(result.RemindersToSend);
        Assert.Equal(ReminderType.RegistrationSevenDays, result.RemindersToSend[0].Type);
        Assert.Equal("2027-04-15", result.RemindersToSend[0].StartAsText);
    }

    [Fact]
    public void Registration_OnceDeadlineMovesNoMoreRemindersForOldDate_ANN005()
    {
        var now = StockholmNow(2027, 4, 15, 9, 0); // the old deadline day, now a plain past date
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 5, 10), null, now.AddDays(-10), deadline: new DateOnly(2027, 5, 1)); // moved from 2027-04-15

        var history = new List<SentReminderDto>
        {
            new("e1", "Event", "2027-04-15", ReminderType.RegistrationSevenDays, now.AddDays(-8)),
            new("e1", "Event", "2027-04-15", ReminderType.RegistrationDeadline, now.AddHours(-1))
        };

        var result = Execute(now, @event, history);

        Assert.Empty(result.RemindersToSend);
    }

    [Fact]
    public void Registration_OldDeadlineHistoryDoesNotBlockNewDeadline_ANN005()
    {
        var now = StockholmNow(2027, 4, 8, 9, 0); // D-7 of the new deadline
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 24), null, now.AddDays(-10), deadline: new DateOnly(2027, 4, 15)); // moved from 2027-04-22

        var history = new List<SentReminderDto>
        {
            new("e1", "Event", "2027-04-22", ReminderType.RegistrationSevenDays, now.AddDays(-7)),
            new("e1", "Event", "2027-04-22", ReminderType.RegistrationDeadline, now.AddDays(-14))
        };

        var result = Execute(now, @event, history);

        Assert.Single(result.RemindersToSend);
        Assert.Equal(ReminderType.RegistrationSevenDays, result.RemindersToSend[0].Type);
        Assert.Equal("2027-04-15", result.RemindersToSend[0].StartAsText);
    }

    [Fact]
    public void Registration_NoDeadlineNoReminder_ANN007()
    {
        var now = StockholmNow(2027, 4, 15, 9, 0);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 24), null, now.AddDays(-10));

        var result = Execute(now, @event);

        Assert.DoesNotContain(result.RemindersToSend, r => r.Type is ReminderType.RegistrationSevenDays or ReminderType.RegistrationDeadline);
    }

    [Fact]
    public void Registration_CancelledEventIgnored_ANN005()
    {
        var now = StockholmNow(2027, 4, 8, 9, 0);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 24), null, now.AddDays(-10), EventStatus.Cancelled, new DateOnly(2027, 4, 15));

        var result = Execute(now, @event);

        Assert.Empty(result.RemindersToSend);
    }

    [Fact]
    public void Registration_MissedSendRetriedLaterOnSameDueDay_ANN010()
    {
        var dueDayMorning = StockholmNow(2027, 4, 8, 9, 0);
        var dueDayAfternoon = StockholmNow(2027, 4, 8, 15, 0);
        var @event = EventWithDeadline("e1", dueDayMorning.AddDays(-10));

        var retry = Execute(dueDayAfternoon, @event);

        Assert.Single(retry.RemindersToSend);
        Assert.Equal(ReminderType.RegistrationSevenDays, retry.RemindersToSend[0].Type);

        var nextDay = Execute(StockholmNow(2027, 4, 9, 9, 0), @event);
        Assert.Empty(nextDay.RemindersToSend);
    }

    [Fact]
    public void Registration_SentEvenWhenEventReminderAlsoDue_ANN007()
    {
        var now = StockholmNow(2027, 4, 15, 9, 0);
        var @event = CreateEvent("e1", "Event", new DateOnly(2027, 4, 15), null, now.AddDays(-10), deadline: new DateOnly(2027, 4, 15));

        var result = Execute(now, @event);

        Assert.Equal(2, result.RemindersToSend.Count);
        Assert.Contains(result.RemindersToSend, r => r.Type == ReminderType.Late && r.Message == "I dag");
        Assert.Contains(result.RemindersToSend, r => r.Type == ReminderType.RegistrationDeadline);
    }
}
