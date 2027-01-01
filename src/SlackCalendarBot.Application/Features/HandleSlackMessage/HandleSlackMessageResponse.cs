namespace SlackCalendarBot.Application.Features.HandleSlackMessage;

/// <summary>
/// The use case's decision. When <see cref="HandlerMustNotSend"/> is set, <see cref="Text"/> has
/// already been put into Slack by the use case — the SLK-009 slow path posted a "a moment" notice
/// and replaced it with this text — so the caller must not send it again (SLK-004: exactly one
/// answer per message).
/// </summary>
public sealed record HandleSlackMessageResponse(
    bool ShouldReply,
    string? Text = null,
    bool ReplyInThread = false,
    bool HandlerMustNotSend = false);
