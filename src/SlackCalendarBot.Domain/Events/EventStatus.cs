namespace SlackCalendarBot.Domain.Events;

/// <summary>
/// The attendance status of a calendar event as assigned by Google Calendar.
/// </summary>
public enum EventStatus
{
    Confirmed,
    Tentative,
    Cancelled,
}
