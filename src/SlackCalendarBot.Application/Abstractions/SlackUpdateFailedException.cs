namespace SlackCalendarBot.Application.Abstractions;

/// <summary>
/// Thrown by <see cref="ISlackClient.UpdateMessageAsync"/> when Slack answered that the update was
/// not applied, for example because the channel does not exist. The update definitely did not take
/// effect, so it is safe to try it again (ANN-010). An unknown outcome is never wrapped in this
/// exception.
/// </summary>
public sealed class SlackUpdateFailedException : Exception
{
    private const string DefaultMessage = "Slack answered that the message was not updated.";

    public SlackUpdateFailedException()
        : base(DefaultMessage)
    {
    }

    public SlackUpdateFailedException(Exception innerException)
        : base(DefaultMessage, innerException)
    {
    }
}
