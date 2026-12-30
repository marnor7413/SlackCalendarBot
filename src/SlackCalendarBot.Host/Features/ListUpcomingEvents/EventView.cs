using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Host.Features.ListUpcomingEvents;

/// <summary>
/// Public representation of a calendar event, returned by the <c>GET /events</c> endpoint.
/// </summary>
public sealed record EventView(
    string Id,
    string Summary,
    string? Description,
    string? Location,
    DateOnly? RegistrationDeadline,
    string Status,
    EventTimeView Start,
    EventTimeView End)
{
    public static EventView From(CalendarEvent calendarEvent) =>
        new(
            calendarEvent.Id,
            calendarEvent.Summary,
            calendarEvent.Description,
            calendarEvent.Location,
            calendarEvent.RegistrationDeadline,
            StatusName(calendarEvent.Status),
            EventTimeView.From(calendarEvent.Start),
            EventTimeView.From(calendarEvent.End));

    private static string StatusName(EventStatus status) => status switch
    {
        EventStatus.Confirmed => "confirmed",
        EventStatus.Tentative => "tentative",
        EventStatus.Cancelled => "cancelled",
        _ => throw new InvalidOperationException($"Unknown event status: {(int)status}"),
    };
}
