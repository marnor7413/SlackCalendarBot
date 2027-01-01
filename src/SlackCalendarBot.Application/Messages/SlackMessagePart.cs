namespace SlackCalendarBot.Application.Messages;

/// <summary>
/// One sendable Slack message (SLK-012): the visible content lives in `Segments` and is never
/// shortened; `Text` is the message's `text` (mobile notifications) and is the only place the
/// content may be trimmed, at most to 4,000 characters after escaping.
/// </summary>
public sealed record SlackMessagePart
{
    /// <summary>
    /// The message's `text`: the visible content escaped exactly once (`&`, then `&lt;`, then
    /// `&gt;` written as entities), at most 4,000 characters, with "..." only when trimmed and
    /// never cut inside an escape or an emoji (SLK-012).
    /// </summary>
    public required string Text { get; init; }

    /// <summary>The block segments, in the order Slack renders them.</summary>
    public required IReadOnlyList<SlackMessageSegment> Segments { get; init; }
}
