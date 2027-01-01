using SlackCalendarBot.Application.Messages;

namespace SlackCalendarBot.Application.Abstractions;

/// <summary>
/// Sends messages to Slack channels and updates already-sent ones.
/// </summary>
public interface ISlackClient
{
    /// <summary>
    /// Sends a message to a channel, optionally in a thread.
    /// </summary>
    /// <param name="channelId">The channel to send to.</param>
    /// <param name="part">The message to send: the block segments for display and the text for
    /// mobile notifications (SLK-012).</param>
    /// <param name="threadTs">The thread to reply in, or null for a new top-level message.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The Slack timestamp (ts) of the sent message. SLK-009 uses it to replace the
    /// "a moment" notice with the real answer.</returns>
    /// <exception cref="SlackSendFailedException">Slack answered that the message was not sent,
    /// for example because the channel does not exist (ANN-010: a definite failure the caller may retry).</exception>
    /// <remarks>
    /// Any other failure leaves the outcome unknown — the message may or may not have been delivered.
    /// Per ANN-010 the caller must not resend it.
    /// </remarks>
    Task<string> SendMessageAsync(string channelId, SlackMessagePart part, string? threadTs = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates a message the bot already sent in a channel.
    /// </summary>
    /// <param name="channelId">The channel the message was sent to.</param>
    /// <param name="ts">The timestamp of the message to update.</param>
    /// <param name="part">The new message: the block segments for display and the text for
    /// mobile notifications (SLK-012).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="SlackUpdateFailedException">Slack answered that the update was not applied,
    /// for example because the channel does not exist (ANN-010: a definite failure the caller may retry).</exception>
    /// <remarks>
    /// Any other failure leaves the outcome unknown — the update may or may not have been applied.
    /// Per ANN-010 the caller must not retry it.
    /// </remarks>
    Task UpdateMessageAsync(string channelId, string ts, SlackMessagePart part, CancellationToken cancellationToken = default);
}
