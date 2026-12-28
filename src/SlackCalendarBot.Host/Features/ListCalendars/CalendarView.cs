using SlackCalendarBot.Domain.Calendars;

namespace SlackCalendarBot.Host.Features.ListCalendars;

/// <summary>
/// Public representation of a calendar, returned by the <c>GET /calendars</c> endpoint.
/// </summary>
public sealed record CalendarView(string Id, string Name, string? Description, string TimeZone)
{
    public static CalendarView From(Calendar calendar) =>
        new(calendar.Id, calendar.Name, calendar.Description, calendar.TimeZone);
}
