namespace SlackCalendarBot.Application.Features.HandleSlackMessage;

/// <summary>
/// The use case's decision. The use case puts every answer and notice into Slack itself, so the
/// handler sends nothing (SLK-004); <see cref="ShouldReply"/> only gates the handler's log line.
/// </summary>
public sealed record HandleSlackMessageResponse(bool ShouldReply);
