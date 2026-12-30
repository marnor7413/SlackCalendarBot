namespace SlackCalendarBot.Application.Abstractions;

/// <summary>
/// Sends messages to Slack channels.
/// </summary>
public interface ISlackClient
{
    /// <summary>
    /// Sends a message to a channel, optionally in a thread.
    /// </summary>
    /// <param name="channelId">The channel to send to.</param>
    /// <param name="text">The message text.</param>
    /// <param name="threadTs">The thread to reply in, or null for a new top-level message.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="SlackSendFailedException">Slack answered that the message was not sent,
    /// for example because the channel does not exist (ANN-010: a definite failure the caller may retry).</exception>
    /// <remarks>
    /// Any other failure leaves the outcome unknown — the message may or may not have been delivered.
    /// Per ANN-010 the caller must not resend it.
    /// </remarks>
    Task SendMessageAsync(string channelId, string text, string? threadTs = null, CancellationToken cancellationToken = default);
}
