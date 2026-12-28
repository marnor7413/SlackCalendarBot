using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Host.Features.ListUpcomingEvents;

/// <summary>
/// Public representation of an event time, returned by the <c>GET /events</c> endpoint.
/// </summary>
public sealed record EventTimeView(DateOnly Date, TimeOnly? Time, string? TimeZone)
{
    public static EventTimeView From(EventTime time) => new(time.Date, time.Time, time.TimeZone);
}
