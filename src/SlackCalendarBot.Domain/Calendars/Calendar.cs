namespace SlackCalendarBot.Domain.Calendars;

/// <summary>
/// A calendar owned by the user in Google Calendar.
/// </summary>
public sealed record Calendar
{
    /// <summary>Unique identifier assigned by Google, e.g. the owner's email address.</summary>
    public required string Id { get; init; }

    /// <summary>Display name of the calendar.</summary>
    public required string Name { get; init; }

    public string? Description { get; init; }

    /// <summary>
    /// The calendar's IANA time zone, e.g. "Europe/Stockholm".
    /// IANA rather than a UTC offset, because the offset changes with daylight saving time.
    /// </summary>
    public required string TimeZone { get; init; }
}
