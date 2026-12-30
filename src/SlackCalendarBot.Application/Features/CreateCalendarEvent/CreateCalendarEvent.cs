using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Application.Features.CreateCalendarEvent;

/// <summary>
/// Creates a single event in the configured calendar, after validating the request against the creation rules.
/// </summary>
public sealed class CreateCalendarEvent
{
    private readonly ICalendarClient _calendarClient;
    private readonly TimeProvider _timeProvider;

    public CreateCalendarEvent(ICalendarClient calendarClient, TimeProvider timeProvider)
    {
        _calendarClient = calendarClient;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Creates the event and returns it in the same shape the calendar lists events in.
    /// </summary>
    /// <param name="summary">Short title of the event. Must not be blank.</param>
    /// <param name="description">Longer text explaining the event, or null if it has none.</param>
    /// <param name="location">Physical or virtual location, or null if it has none.</param>
    /// <param name="registrationDeadline">The last day for registration, or null if the event has none.</param>
    /// <param name="start">The point in time the event starts, with an optional explicit IANA time zone.</param>
    /// <param name="end">The point in time the event ends, with an optional explicit IANA time zone.</param>
    /// <param name="calendarId">The calendar to create the event in.</param>
    /// <param name="fallbackTimeZone">IANA time zone used when start or end does not state one.</param>
    /// <exception cref="SlackCalendarBot.Domain.Events.NewEventRejectedException">The request violates one of the creation rules; no client call is made.</exception>
    /// <exception cref="EventCreationRequiresApprovalException">The calendar service requires approval by a person.</exception>
    /// <exception cref="EventCreationOutcomeUnknownException">The request was sent but the outcome cannot be confirmed.</exception>
    public Task<CalendarEvent> ExecuteAsync(
        string? summary,
        string? description,
        string? location,
        DateOnly? registrationDeadline,
        EventTime start,
        EventTime end,
        string calendarId,
        string fallbackTimeZone,
        CancellationToken cancellationToken)
    {
        var newEvent = NewEvent.Create(
            summary,
            description,
            location,
            registrationDeadline,
            start,
            end,
            fallbackTimeZone,
            _timeProvider.GetUtcNow());
        return _calendarClient.CreateEventAsync(calendarId, newEvent, cancellationToken);
    }
}
