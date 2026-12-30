using System.Globalization;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Domain.Events;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.AnnounceUpcomingEvents;

public class AnnounceUpcomingEventsTests
{
    private readonly AnnounceUpcomingEventsService _service = new();

    private CalendarEvent CreateEvent(string id, string summary, DateOnly date, TimeOnly? time, DateTimeOffset created, EventStatus status = EventStatus.Confirmed)
    {
        return new CalendarEvent
        {
            Id = id,
            Summary = summary,
            Created = created,
            Status = status,
            Start = new EventTime { Date = date, Time = time, TimeZone = "Europe/Stockholm" },
            End = new EventTime { Date = date, Time = time.HasValue ? time.Value.AddHours(1) : null, TimeZone = "Europe/Stockholm" },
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
            new("e1", "2027-04-08 10:00", ReminderType.DayBefore, now.AddHours(-1))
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
}
