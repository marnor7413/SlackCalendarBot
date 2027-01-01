namespace SlackCalendarBot.Application.Messages;

/// <summary>
/// How Slack renders a block segment (SLK-012): Markdown renders the LLM answer's inline markup
/// (LLM-014), while PlainText keeps the reminder's calendar data from rendering as links or
/// mentions.
/// </summary>
public enum SlackMessageSegmentKind
{
    Markdown,
    PlainText
}
