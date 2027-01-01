using System.Text;

namespace SlackCalendarBot.Application.Messages;

/// <summary>
/// Builds the messages the bot sends (SLK-012). The visible content is sent exactly as
/// composed and is never shortened; only a message's <c>text</c> may be trimmed, at most to
/// 4,000 characters after escaping. Answers become Markdown parts split at Slack's
/// 12,000-character per-message limit, the last one ending with the thread note once, when
/// asked (SLK-010); reminders become one part of plain section segments split at Slack's
/// 3,000-character section limit. Whole-channel mentions are stripped from every message
/// (SLK-013).
/// </summary>
public static class SlackMessageFormatter
{
    /// <summary>Slack's published limit for one Markdown message: 12,000 characters.</summary>
    public const int MaxMarkdownCharacters = 12_000;

    /// <summary>Slack's published limit for the text of one section block: 3,000 characters.</summary>
    public const int MaxSectionCharacters = 3_000;

    /// <summary>Slack's published limit for a message's <c>text</c> (<c>msg_too_long</c>): 4,000 characters.</summary>
    public const int MaxMessageTextCharacters = 4_000;

    /// <summary>
    /// The short note that ends every channel answer, telling the member how to ask more
    /// (SLK-010).
    /// </summary>
    public const string ThreadNoteText = "Vill du skriva mer? Börja med @kalenderbert eller skriv till mig privat.";

    private const string Ellipsis = "...";
    private static readonly string[] WholeChannelMentions =
    [
        "<!channel>",
        "<!here>",
        "<!everyone>"
    ];

    /// <summary>
    /// Builds the part(s) that deliver an answer. The answer is never shortened (SLK-012); when
    /// it would exceed the per-message Markdown limit it is split at line boundaries, keeping one
    /// event per line, and only a line of its own that does not fit is split between words
    /// (LLM-014). Whole-channel mentions are removed first (SLK-013). When
    /// <paramref name="withThreadNote" /> is set, the thread note (SLK-010) is the last content
    /// of the final part, appearing once.
    /// </summary>
    public static IReadOnlyList<SlackMessagePart> BuildAnswer(string answer, bool withThreadNote)
    {
        var content = StripWholeChannelMentions(answer);

        // Budget the last part for the note so no part is ever sent over the Markdown limit.
        var maxPerPart = withThreadNote
            ? MaxMarkdownCharacters - 1 - ThreadNoteText.Length
            : MaxMarkdownCharacters;
        var pieces = SplitIntoPieces(content, maxPerPart);

        var parts = new List<SlackMessagePart>(pieces.Count);
        for (var index = 0; index < pieces.Count; index++)
        {
            var piece = pieces[index];
            if (index == pieces.Count - 1 && withThreadNote)
            {
                piece = $"{piece}\n{ThreadNoteText}";
            }

            parts.Add(new SlackMessagePart
            {
                Segments = [Segment(SlackMessageSegmentKind.Markdown, piece)],
                Text = BuildText(piece)
            });
        }

        return parts;
    }

    /// <summary>
    /// Builds the single part that delivers a reminder. The reminder is never shortened
    /// (SLK-012); when it would exceed the section limit it is split at line boundaries into
    /// plain section segments so a reminder stays plain. Whole-channel mentions are removed
    /// (SLK-013).
    /// </summary>
    public static SlackMessagePart BuildReminder(string reminder)
    {
        var content = StripWholeChannelMentions(reminder);
        var pieces = SplitIntoPieces(content, MaxSectionCharacters);

        return new SlackMessagePart
        {
            Segments = pieces.Select(piece => Segment(SlackMessageSegmentKind.PlainText, piece)).ToList(),
            Text = BuildText(content)
        };
    }

    private static SlackMessageSegment Segment(SlackMessageSegmentKind kind, string content)
        => new() { Kind = kind, Content = content };

    /// <summary>
    /// Builds a part's <c>text</c> (SLK-012): the visible content escaped exactly once and, when
    /// it would exceed the message limit, trimmed to 4,000 characters with "..." added, never cut
    /// inside an escape or an emoji.
    /// </summary>
    private static string BuildText(string visibleContent)
        => TrimEscapedToLimit(EscapeForMessageText(visibleContent));

    /// <summary>
    /// Escapes <c>&amp;</c>, then <c>&lt;</c>, then <c>&gt;</c> — in that order, so the entities
    /// written by the earlier steps are never re-escaped and each character is escaped exactly
    /// once (SLK-012).
    /// </summary>
    private static string EscapeForMessageText(string text)
        => text
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);

    /// <summary>
    /// Trims an escaped <c>text</c> to the 4,000-character limit. The cut is backed off to a
    /// grapheme boundary and before any escape whose end would fall past the cut, so it never
    /// leaves a dangling <c>&amp;…</c> or splits an emoji (SLK-012).
    /// </summary>
    private static string TrimEscapedToLimit(string escaped)
    {
        if (escaped.Length <= MaxMessageTextCharacters)
        {
            return escaped;
        }

        var cut = MaxMessageTextCharacters - Ellipsis.Length;
        while (cut > 0 && !IsSafeTrimPosition(escaped, cut))
        {
            cut--;
        }

        while (cut > 0)
        {
            var entityStart = escaped.LastIndexOf('&', cut - 1);
            if (entityStart < 0)
            {
                break;
            }

            var entityEnd = escaped.IndexOf(';', entityStart, cut - entityStart);
            if (entityEnd >= 0)
            {
                break; // a complete escape ends before the cut, so cutting there is safe
            }

            cut = entityStart; // an escape is split at the cut, so step back before it
        }

        return string.Concat(escaped.AsSpan(0, cut), Ellipsis);
    }

    /// <summary>
    /// Whether <paramref name="text" /> can be cut before index <paramref name="index" /> without
    /// splitting a grapheme (SLK-012): not in the middle of a UTF-16 surrogate pair (which would
    /// corrupt the string) and not on either side of a ZWJ (which would pull one part of a
    /// joined emoji out of it).
    /// </summary>
    private static bool IsSafeTrimPosition(string text, int index)
    {
        if (index > text.Length || index == 0)
        {
            return false;
        }

        var before = text[index - 1];
        if (char.IsHighSurrogate(before) || char.IsLowSurrogate(text[index]))
        {
            return false;
        }

        return before != '\u200D' && text[index] != '\u200D';
    }

    /// <summary>
    /// Splits text into pieces of at most <paramref name="maxCharacters" />. Pieces are cut
    /// between lines first so an answer keeps one event per line (LLM-014); only a line of its
    /// own that does not fit is split between words (SLK-012). Whole lines are never cut, so no
    /// visible content is lost.
    /// </summary>
    private static List<string> SplitIntoPieces(string text, int maxCharacters)
    {
        var pieces = new List<string>();
        var current = new StringBuilder();

        foreach (var line in text.Split('\n'))
        {
            if (current.Length > 0 && current.Length + 1 + line.Length > maxCharacters)
            {
                pieces.Add(current.ToString());
                current.Clear();
            }

            if (line.Length > maxCharacters)
            {
                if (current.Length > 0)
                {
                    pieces.Add(current.ToString());
                    current.Clear();
                }

                pieces.AddRange(SplitLongLine(line, maxCharacters));
                continue;
            }

            if (current.Length > 0)
            {
                current.Append('\n');
            }

            current.Append(line);
        }

        if (current.Length > 0)
        {
            pieces.Add(current.ToString());
        }

        // An empty input still becomes one sendable part (SLK-012).
        if (pieces.Count == 0)
        {
            pieces.Add(string.Empty);
        }

        return pieces;
    }

    /// <summary>
    /// Splits one over-long line at word boundaries (SLK-012). A single word longer than the
    /// limit is cut as a last resort, which never happens for the texts this bot composes.
    /// </summary>
    private static List<string> SplitLongLine(string line, int maxCharacters)
    {
        var pieces = new List<string>();
        var current = new StringBuilder();

        foreach (var word in line.Split(' '))
        {
            if (current.Length > 0 && current.Length + 1 + word.Length > maxCharacters)
            {
                pieces.Add(current.ToString());
                current.Clear();
            }

            if (word.Length > maxCharacters)
            {
                if (current.Length > 0)
                {
                    pieces.Add(current.ToString());
                    current.Clear();
                }

                pieces.AddRange(word.Chunk(maxCharacters).Select(chunk => new string(chunk)));
                continue;
            }

            if (current.Length > 0)
            {
                current.Append(' ');
            }

            current.Append(word);
        }

        if (current.Length > 0)
        {
            pieces.Add(current.ToString());
        }

        return pieces;
    }

    /// <summary>
    /// Removes <c>&lt;!channel&gt;</c>, <c>&lt;!here&gt;</c> and <c>&lt;!everyone&gt;</c>, so no
    /// message the bot sends can summon the whole channel (SLK-013). A separator left behind by
    /// a removed token stays: it carries no meaning. Tokens are matched exactly; no other
    /// mention form is treated as a whole-channel notification yet.
    /// </summary>
    private static string StripWholeChannelMentions(string text)
    {
        var result = text;
        foreach (var mention in WholeChannelMentions)
        {
            result = result.Replace(mention, string.Empty, StringComparison.Ordinal);
        }

        return result;
    }
}
