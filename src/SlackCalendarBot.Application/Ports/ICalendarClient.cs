using SlackCalendarBot.Domain.Calendars;

namespace SlackCalendarBot.Application.Ports;

/// <summary>
/// Reads calendars from the calendar service.
/// </summary>
public interface ICalendarClient
{
    Task<IReadOnlyList<Calendar>> ListCalendarsAsync(CancellationToken cancellationToken);
}
