namespace SlackCalendarBot.Application.Abstractions;

/// <summary>
/// The configured calendar of the association: which calendar, how many days ahead to look and in
/// which time zone the members live (the server time zone is never used).
/// </summary>
public interface ICalendarConfiguration
{
    string CalendarId { get; }
    int DaysAhead { get; }
    string TimeZone { get; }
}
