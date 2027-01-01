namespace SlackCalendarBot.Application.Messages;

/// <summary>
/// One block segment of a Slack message (SLK-012): it carries the display content, which is sent
/// to Slack exactly as it should render and is never shortened.
/// </summary>
public sealed record SlackMessageSegment
{
    /// <summary>Whether the content renders as Markdown or as PlainText.</summary>
    public required SlackMessageSegmentKind Kind { get; init; }

    /// <summary>The display content, never shortened (SLK-012).</summary>
    public required string Content { get; init; }
}
