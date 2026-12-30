using SlackCalendarBot.Domain.Events;
using Xunit;

namespace SlackCalendarBot.Domain.Tests;

public sealed class NewEventTests
{
    private const string Stockholm = "Europe/Stockholm";

    [Fact]
    public void NewEvent_EmptySummary_Throws()
    {
        var ex = Assert.Throws<NewEventRejectedException>(() => Create(summary: ""));

        Assert.Contains("summary", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NewEvent_WhitespaceSummary_Throws()
    {
        var ex = Assert.Throws<NewEventRejectedException>(() => Create(summary: "   "));

        Assert.Contains("summary", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NewEvent_StartTimedEndAllDay_Throws()
    {
        Assert.Throws<NewEventRejectedException>(() => Create(
            start: Timed(Stockholm, Day(2027, 3, 30), Time(10, 0)),
            end: AllDay(Day(2027, 3, 30))));
    }

    [Fact]
    public void NewEvent_StartAllDayEndTimed_Throws()
    {
        Assert.Throws<NewEventRejectedException>(() => Create(
            start: AllDay(Day(2027, 3, 30)),
            end: Timed(Stockholm, Day(2027, 3, 30), Time(12, 0))));
    }

    [Fact]
    public void NewEvent_StartAndEndInDifferentTimeZones_Throws()
    {
        Assert.Throws<NewEventRejectedException>(() => Create(
            start: Timed(Stockholm, Day(2027, 3, 30), Time(10, 0)),
            end: Timed("America/New_York", Day(2027, 3, 30), Time(11, 0))));
    }

    [Fact]
    public void NewEvent_StartWithoutTimeZoneAndEndWithFallbackZone_UsesFallback()
    {
        var ex = Create(
            start: Timed(Day(2027, 3, 30), Time(10, 0)),
            end: Timed(Stockholm, Day(2027, 3, 30), Time(11, 0)));

        Assert.Equal(Stockholm, ex.TimeZone);
    }

    [Fact]
    public void NewEvent_UnknownTimeZone_Throws()
    {
        var ex = Assert.Throws<NewEventRejectedException>(() => Create(
            start: Timed("Mars/Base", Day(2027, 3, 30), Time(10, 0)),
            end: Timed("Mars/Base", Day(2027, 3, 30), Time(11, 0))));

        Assert.Contains("Mars/Base", ex.Message);
    }

    [Fact]
    public void NewEvent_StartTimeSkippedBySpringForward_Throws()
    {
        // Europe/Stockholm skips 02:00-03:00 on 2027-03-28, so 02:30 does not exist.
        var ex = Assert.Throws<NewEventRejectedException>(() => Create(
            start: Timed(Stockholm, Day(2027, 3, 28), Time(2, 30)),
            end: Timed(Stockholm, Day(2027, 3, 28), Time(4, 0)),
            nowUtc: Utc(2027, 3, 27, 12, 0)));

        Assert.Contains("does not exist", ex.Message);
    }

    [Fact]
    public void NewEvent_EndTimeSkippedBySpringForward_Throws()
    {
        var ex = Assert.Throws<NewEventRejectedException>(() => Create(
            start: Timed(Stockholm, Day(2027, 3, 28), Time(1, 30)),
            end: Timed(Stockholm, Day(2027, 3, 28), Time(2, 45)),
            nowUtc: Utc(2027, 3, 27, 12, 0)));

        Assert.Contains("does not exist", ex.Message);
    }

    [Fact]
    public void NewEvent_EndBeforeStart_Throws()
    {
        Assert.Throws<NewEventRejectedException>(() => Create(
            start: Timed(Stockholm, Day(2027, 3, 30), Time(11, 0)),
            end: Timed(Stockholm, Day(2027, 3, 30), Time(10, 0))));
    }

    [Fact]
    public void NewEvent_EndIsSameAsStart_Throws()
    {
        Assert.Throws<NewEventRejectedException>(() => Create(
            start: Timed(Stockholm, Day(2027, 3, 30), Time(10, 0)),
            end: Timed(Stockholm, Day(2027, 3, 30), Time(10, 0))));
    }

    [Fact]
    public void NewEvent_AllDayEndBeforeStart_Throws()
    {
        Assert.Throws<NewEventRejectedException>(() => Create(
            start: AllDay(Day(2027, 3, 30)),
            end: AllDay(Day(2027, 3, 28))));
    }

    [Fact]
    public void NewEvent_StartAlreadyInPast_Throws_CAL008()
    {
        var ex = Assert.Throws<NewEventRejectedException>(() => Create(
            start: Timed(Stockholm, Day(2027, 3, 27), Time(9, 0)),
            end: Timed(Stockholm, Day(2027, 3, 27), Time(10, 0)),
            nowUtc: Utc(2027, 3, 28, 12, 0)));

        Assert.Contains("started", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NewEvent_StartsExactlyAtNowUtc_Throws_CAL008()
    {
        // 10:00 Europe/Stockholm on 2027-03-30 is 08:00 UTC (CEST is in effect since 2027-03-28).
        var ex = Assert.Throws<NewEventRejectedException>(() => Create(
            start: Timed(Stockholm, Day(2027, 3, 30), Time(10, 0)),
            end: Timed(Stockholm, Day(2027, 3, 30), Time(11, 0)),
            nowUtc: Utc(2027, 3, 30, 8, 0)));

        Assert.Contains("started", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NewEvent_AllDayStartsBeforeToday_Throws_CAL008()
    {
        Assert.Throws<NewEventRejectedException>(() => Create(
            start: AllDay(Day(2027, 3, 27)),
            end: AllDay(Day(2027, 3, 27)),
            nowUtc: Utc(2027, 3, 28, 8, 0)));
    }

    [Fact]
    public void NewEvent_AllDayStartsToday_IsAllowed_CAL008()
    {
        var ex = Create(
            start: AllDay(Day(2027, 3, 28)),
            end: AllDay(Day(2027, 3, 28)),
            nowUtc: Utc(2027, 3, 28, 8, 0));

        Assert.True(ex.AllDay);
    }

    [Fact]
    public void NewEvent_ValidTimedInSummerTime_CreatesEvent()
    {
        // July: Europe/Stockholm is on summer time (UTC+2), so 14:00 local is 12:00 UTC.
        var ex = Create(
            start: Timed(Stockholm, Day(2027, 7, 15), Time(14, 0)),
            end: Timed(Stockholm, Day(2027, 7, 15), Time(15, 0)),
            nowUtc: Utc(2027, 7, 15, 10, 0));

        Assert.Equal(Stockholm, ex.TimeZone);
        Assert.False(ex.AllDay);
    }

    [Fact]
    public void NewEvent_ValidTimedInWinterTime_CreatesEvent()
    {
        // January: Europe/Stockholm is on winter time (UTC+1), so 09:30 local is 08:30 UTC.
        var ex = Create(
            start: Timed(Stockholm, Day(2027, 1, 15), Time(9, 30)),
            end: Timed(Stockholm, Day(2027, 1, 15), Time(10, 30)),
            nowUtc: Utc(2027, 1, 15, 7, 0));

        Assert.Equal(Stockholm, ex.TimeZone);
        Assert.False(ex.AllDay);
    }

    [Fact]
    public void NewEvent_ValidAllDayOneDay_CreatesEvent()
    {
        var ex = Create(
            start: AllDay(Day(2027, 4, 5)),
            end: AllDay(Day(2027, 4, 5)));

        Assert.True(ex.AllDay);
        Assert.Equal(Day(2027, 4, 5), ex.End.Date);
    }

    [Fact]
    public void NewEvent_ValidAllDayMultiDay_CreatesEvent()
    {
        var ex = Create(
            start: AllDay(Day(2027, 4, 5)),
            end: AllDay(Day(2027, 4, 8)));

        Assert.True(ex.AllDay);
        Assert.Equal(Day(2027, 4, 8), ex.End.Date);
    }

    [Fact]
    public void NewEvent_Properties_AreKept()
    {
        var start = Timed(Stockholm, Day(2027, 3, 30), Time(10, 0));
        var end = Timed(Stockholm, Day(2027, 3, 30), Time(11, 0));

        var ex = Create(
            summary: "  Tea with the team  ",
            description: "Bring cake",
            location: "Kantinen",
            start: start,
            end: end);

        Assert.Equal("Tea with the team", ex.Summary);
        Assert.Equal("Bring cake", ex.Description);
        Assert.Equal("Kantinen", ex.Location);
        Assert.Equal(start, ex.Start);
        Assert.Equal(end, ex.End);
    }

    [Fact]
    public void NewEvent_RegistrationDeadlineSet_IsKept_CAL011()
    {
        var deadline = new DateOnly(2027, 3, 15);

        var ex = Create(registrationDeadline: deadline);

        Assert.Equal(deadline, ex.RegistrationDeadline);
    }

    [Fact]
    public void NewEvent_RegistrationDeadlineNotSet_IsNull_CAL011()
    {
        var ex = Create();

        Assert.Null(ex.RegistrationDeadline);
    }

    [Fact]
    public void NewEvent_PastRegistrationDeadline_IsAccepted_CAL011()
    {
        var ex = Create(registrationDeadline: new DateOnly(2027, 1, 1));

        Assert.Equal(new DateOnly(2027, 1, 1), ex.RegistrationDeadline);
    }

    // Default: a valid event today, 2027-03-30, 10:00-11:00 Europe/Stockholm, checked against a now in the past.
    private static NewEvent Create(
        string? summary = "Tea with the team",
        string? description = null,
        string? location = null,
        DateOnly? registrationDeadline = null,
        EventTime? start = null,
        EventTime? end = null,
        string fallbackTimeZone = Stockholm,
        DateTimeOffset? nowUtc = null)
        => NewEvent.Create(
            summary,
            description,
            location,
            registrationDeadline,
            start ?? Timed(Stockholm, Day(2027, 3, 30), Time(10, 0)),
            end ?? Timed(Stockholm, Day(2027, 3, 30), Time(11, 0)),
            fallbackTimeZone,
            nowUtc ?? Utc(2027, 3, 29, 12, 0));

    private static EventTime AllDay(DateOnly date) => new() { Date = date };

    private static EventTime Timed(string timeZone, DateOnly date, TimeOnly time) => new() { Date = date, Time = time, TimeZone = timeZone };

    private static EventTime Timed(DateOnly date, TimeOnly time) => new() { Date = date, Time = time };

    private static DateOnly Day(int year, int month, int day) => new(year, month, day);

    private static TimeOnly Time(int hour, int minute) => new(hour, minute);

    private static DateTimeOffset Utc(int year, int month, int day, int hour, int minute)
        => new(year, month, day, hour, minute, 0, TimeSpan.Zero);
}
