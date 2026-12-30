using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Host.Features.CreateCalendarEvent;

/// <summary>
/// Request to create a calendar event.
/// </summary>
public sealed record CreateEventRequest(
    string Summary,
    string? Description,
    string? Location,
    DateOnly? RegistrationDeadline,
    EventTimeRequest Start,
    EventTimeRequest End);

/// <summary>
/// Request for an event time, matching the shape of the EventTime domain object.
/// </summary>
public sealed record EventTimeRequest(
    DateOnly Date,
    TimeOnly? Time,
    string? TimeZone)
{
    public EventTime ToDomain() => new() { Date = Date, Time = Time, TimeZone = TimeZone };
}
