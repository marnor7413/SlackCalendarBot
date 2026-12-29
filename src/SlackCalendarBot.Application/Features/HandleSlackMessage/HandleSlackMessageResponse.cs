namespace SlackCalendarBot.Application.Features.HandleSlackMessage;

public sealed record HandleSlackMessageResponse(
    bool ShouldReply,
    string? Text = null,
    bool ReplyInThread = false);
