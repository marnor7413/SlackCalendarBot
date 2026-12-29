namespace SlackCalendarBot.Application.Abstractions;

/// <summary>
/// Thrown by <see cref="ICalendarClient.CreateEventAsync"/> when the request reached the calendar
/// service but the outcome cannot be confirmed, for example on a timeout or a lost connection.
/// The event may or may not have been created.
/// </summary>
public sealed class EventCreationOutcomeUnknownException : Exception
{
    private const string DefaultMessage = "The outcome of the event creation is unknown: the event may or may not have been created.";

    public EventCreationOutcomeUnknownException()
        : base(DefaultMessage)
    {
    }

    public EventCreationOutcomeUnknownException(Exception innerException)
        : base(DefaultMessage, innerException)
    {
    }
}
