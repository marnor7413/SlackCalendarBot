namespace SlackCalendarBot.Application.Abstractions;

/// <summary>
/// Thrown by <see cref="ICalendarClient.CreateEventAsync"/> when the calendar service accepts the
/// request but a person must approve the event before it appears in the calendar.
/// </summary>
public sealed class EventCreationRequiresApprovalException : Exception
{
    private const string DefaultMessage = "The calendar service accepted the request, but a person must approve the event before it appears in the calendar.";

    public EventCreationRequiresApprovalException()
        : base(DefaultMessage)
    {
    }

    public EventCreationRequiresApprovalException(Exception innerException)
        : base(DefaultMessage, innerException)
    {
    }
}
