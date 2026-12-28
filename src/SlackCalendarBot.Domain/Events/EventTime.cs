namespace SlackCalendarBot.Domain.Events;

/// <summary>
/// A point in time of an event: a date for all-day events, or a local date and time with an IANA time zone for timed events.
/// </summary>
public sealed record EventTime
{
    /// <summary>The day the event takes place on.</summary>
    public required DateOnly Date { get; init; }

    /// <summary>
    /// The time of the event. Set for timed events, null for all-day events.
    /// </summary>
    public TimeOnly? Time { get; init; }

    /// <summary>
    /// The event's IANA time zone, e.g. "Europe/Stockholm". Set for timed events, null for all-day events.
    /// IANA rather than a UTC offset, because the offset changes with daylight saving time.
    /// All-day events span a whole day, so they have no time zone.
    /// </summary>
    public string? TimeZone { get; init; }
}
