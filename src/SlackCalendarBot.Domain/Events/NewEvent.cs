namespace SlackCalendarBot.Domain.Events;

/// <summary>
/// A request to create one event in the user's calendar, already validated against the creation rules.
/// Cannot be created when the request violates a rule, see <see cref="NewEventRejectedException"/>.
/// </summary>
public sealed record NewEvent
{
    /// <summary>Short title of the event to create.</summary>
    public required string Summary { get; init; }

    /// <summary>Longer text explaining the event, or null if the event has none.</summary>
    public string? Description { get; init; }

    /// <summary>Physical or virtual location of the event, or null if it has none.</summary>
    public string? Location { get; init; }

    /// <summary>The last day for registration, or null if the event has none.</summary>
    public DateOnly? RegistrationDeadline { get; init; }

    /// <summary>The point in time the event starts, as provided by the caller.</summary>
    public required EventTime Start { get; init; }

    /// <summary>The point in time the event ends, as provided by the caller.</summary>
    public required EventTime End { get; init; }

    /// <summary>
    /// The effective IANA time zone both start and end are in, e.g. "Europe/Stockholm",
    /// taken from the caller or resolved from the fallback.
    /// </summary>
    public required string TimeZone { get; init; }

    /// <summary>True when the event spans whole days and has no time.</summary>
    public bool AllDay => Start.Time is null;

    private NewEvent()
    {
    }

    /// <summary>
    /// Validates a creation request and returns the new event when it is accepted.
    /// </summary>
    /// <param name="summary">Short title of the event. Must not be blank.</param>
    /// <param name="description">Longer text explaining the event, or null if it has none.</param>
    /// <param name="location">Physical or virtual location, or null if it has none.</param>
    /// <param name="registrationDeadline">The last day for registration, or null if the event has none.</param>
    /// <param name="start">The point in time the event starts, with an optional explicit IANA time zone.</param>
    /// <param name="end">The point in time the event ends, with an optional explicit IANA time zone.</param>
    /// <param name="fallbackTimeZone">IANA time zone used when start or end does not state one, e.g. "Europe/Stockholm".</param>
    /// <param name="nowUtc">The current time in UTC, used to check that the event has not already started (CAL-008).</param>
    /// <exception cref="NewEventRejectedException">The request violates one of the creation rules.</exception>
    public static NewEvent Create(
        string? summary,
        string? description,
        string? location,
        DateOnly? registrationDeadline,
        EventTime start,
        EventTime end,
        string fallbackTimeZone,
        DateTimeOffset nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackTimeZone);
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(end);

        if (string.IsNullOrWhiteSpace(summary))
        {
            throw new NewEventRejectedException("The summary must not be blank.");
        }

        if (IsAllDay(start) != IsAllDay(end))
        {
            throw new NewEventRejectedException("The event start and end must both have a time, or both be all-day.");
        }

        var startZone = EffectiveTimeZone(start, fallbackTimeZone);
        var endZone = EffectiveTimeZone(end, fallbackTimeZone);
        if (!string.Equals(startZone, endZone, StringComparison.Ordinal))
        {
            throw new NewEventRejectedException("The event start and end must be in the same time zone.");
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(startZone, out var timeZone))
        {
            throw new NewEventRejectedException($"The time zone '{startZone}' is not a known IANA time zone.");
        }

        EnsureLocalTimeExists(start, timeZone);
        EnsureLocalTimeExists(end, timeZone);

        if (start.Time is { } startTime)
        {
            // end.Time is set too, because the mixed timed/all-day case was rejected above.
            var startUtc = ToUtc(start.Date, startTime, timeZone);
            var endUtc = ToUtc(end.Date, end.Time!.Value, timeZone);
            if (endUtc <= startUtc)
            {
                throw new NewEventRejectedException("The event end time must be after its start time.");
            }

            // CAL-008: The bot does not create events that have already started.
            if (startUtc <= nowUtc)
            {
                throw new NewEventRejectedException("The event has already started.");
            }
        }
        else
        {
            // A single-day event starts and ends on the same day, so only an earlier end date is invalid.
            if (end.Date < start.Date)
            {
                throw new NewEventRejectedException("The event end date must not be before its start date.");
            }

            // CAL-008: The bot does not create events that have already started.
            var localToday = TimeZoneInfo.ConvertTimeFromUtc(nowUtc.UtcDateTime, timeZone);
            var today = new DateOnly(localToday.Year, localToday.Month, localToday.Day);
            if (start.Date < today)
            {
                throw new NewEventRejectedException("The event has already started.");
            }
        }

        return new NewEvent
        {
            Summary = summary.Trim(),
            Description = description,
            Location = location,
            RegistrationDeadline = registrationDeadline,
            Start = start,
            End = end,
            TimeZone = startZone
        };
    }

    private static bool IsAllDay(EventTime time) => time.Time is null;

    private static string EffectiveTimeZone(EventTime time, string fallbackTimeZone)
        => time.TimeZone is { Length: > 0 } timeZone ? timeZone : fallbackTimeZone;

    private static void EnsureLocalTimeExists(EventTime time, TimeZoneInfo timeZone)
    {
        var localTime = time.Time is { } dayTime
            ? time.Date.ToDateTime(dayTime)
            : time.Date.ToDateTime(TimeOnly.MinValue);

        if (timeZone.IsInvalidTime(localTime))
        {
            throw new NewEventRejectedException(
                $"The local time {localTime:yyyy-MM-dd HH:mm} does not exist in the {timeZone.Id} time zone (daylight saving time).");
        }
    }

    private static DateTimeOffset ToUtc(DateOnly date, TimeOnly time, TimeZoneInfo timeZone)
        => new(TimeZoneInfo.ConvertTime(date.ToDateTime(time), timeZone, TimeZoneInfo.Utc));
}
