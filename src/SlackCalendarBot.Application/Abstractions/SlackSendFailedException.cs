namespace SlackCalendarBot.Application.Abstractions;

/// <summary>
/// Thrown by <see cref="ISlackClient.SendMessageAsync"/> when Slack answered that the message was not
/// sent, for example because the channel does not exist. The message definitely did not reach the
/// channel, so it is safe to resend it (ANN-010). An unknown outcome is never wrapped in this exception.
/// </summary>
public sealed class SlackSendFailedException : Exception
{
    private const string DefaultMessage = "Slack answered that the message was not sent.";

    public SlackSendFailedException()
        : base(DefaultMessage)
    {
    }

    public SlackSendFailedException(Exception innerException)
        : base(DefaultMessage, innerException)
    {
    }
}
