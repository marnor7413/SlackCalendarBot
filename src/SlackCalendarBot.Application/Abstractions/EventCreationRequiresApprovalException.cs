namespace SlackCalendarBot.Application.Abstractions;

/// <summary>
/// Thrown by <see cref="ICalendarClient.CreateEventAsync"/> when the calendar service accepts the
/// request but a person must approve the event before it appears in the calendar.
/// </summary>
public sealed class EventCreationRequiresApprovalException : Exception
{
}
