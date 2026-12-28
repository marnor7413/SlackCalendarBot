using SlackCalendarBot.Domain.Calendars;
using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Application.Ports;

/// <summary>
/// Reads calendars and events from the calendar service.
/// </summary>
public interface ICalendarClient
{
    Task<IReadOnlyList<Calendar>> ListCalendarsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Lists the events between <paramref name="startUtc"/> and <paramref name="endUtc"/>.
    /// <paramref name="timeZone"/> is the IANA time zone the calendar is kept in,
    /// used to express the window in local time without a UTC offset.
    /// </summary>
    Task<IReadOnlyList<CalendarEvent>> ListUpcomingEventsAsync(
        string calendarId,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        string timeZone,
        CancellationToken cancellationToken);
}
