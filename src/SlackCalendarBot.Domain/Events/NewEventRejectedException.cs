namespace SlackCalendarBot.Domain.Events;

/// <summary>
/// Thrown when a request to create an event violates one of the creation rules.
/// The message is safe to show to the caller.
/// </summary>
public sealed class NewEventRejectedException : Exception
{
    public NewEventRejectedException(string reason) : base(reason)
    {
    }
}
