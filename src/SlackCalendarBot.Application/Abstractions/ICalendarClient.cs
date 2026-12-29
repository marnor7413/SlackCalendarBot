using SlackCalendarBot.Domain.Calendars;
using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Application.Abstractions;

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

    /// <summary>
    /// Creates a validated event in the given calendar and returns it in the same shape
    /// <see cref="ListUpcomingEventsAsync"/> returns events.
    /// The call is not idempotent: the implementation must make exactly one underlying call and never retry.
    /// </summary>
    /// <exception cref="EventCreationRequiresApprovalException">The calendar service requires approval by a person.</exception>
    /// <exception cref="EventCreationOutcomeUnknownException">The request was sent but the outcome cannot be confirmed; the event may have been created.</exception>
    /// <exception cref="InvalidOperationException">The calendar service returned an error.</exception>
    Task<CalendarEvent> CreateEventAsync(
        string calendarId,
        NewEvent newEvent,
        CancellationToken cancellationToken);
}
