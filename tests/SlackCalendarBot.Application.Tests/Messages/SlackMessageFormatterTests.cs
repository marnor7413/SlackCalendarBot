using SlackCalendarBot.Application.Messages;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Messages;

public class SlackMessageFormatterTests
{
    // A single grapheme (a family emoji) that spans eight UTF-16 units, used to prove a trim
    // never splits a grapheme (SLK-012).
    private const string FamilyEmoji = "\U0001F468‍\U0001F469‍\U0001F467";

    [Fact]
    public void BuildAnswer_WhenAnswerFitsInOneMessage_KeepsItWholeInOnePart_Slk012()
    {
        var answer = "Kommande händelser:\nStäddag — måndag 11 jan";

        var parts = SlackMessageFormatter.BuildAnswer(answer, withThreadNote: false);

        var part = Assert.Single(parts);
        Assert.Equal(SlackMessageSegmentKind.Markdown, part.Segments[0].Kind);
        Assert.Equal(answer, part.Segments[0].Content);
        Assert.Equal(answer, part.Text);
    }

    [Fact]
    public void BuildAnswer_WhenAnswerIsAtMarkdownLimit_SplitsToOnePart_Slk012()
    {
        var answer = new string('a', SlackMessageFormatter.MaxMarkdownCharacters);

        var parts = SlackMessageFormatter.BuildAnswer(answer, withThreadNote: false);

        Assert.Equal(answer, Assert.Single(parts).Segments[0].Content);
    }

    [Fact]
    public void BuildAnswer_WhenAnswerJustOverMarkdownLimit_SplitsAcrossTwoPartsKeepingWholeAnswer_Slk012()
    {
        var answer = new string('a', SlackMessageFormatter.MaxMarkdownCharacters + 1);

        var parts = SlackMessageFormatter.BuildAnswer(answer, withThreadNote: false);

        Assert.Equal(2, parts.Count);
        Assert.Equal(new string('a', SlackMessageFormatter.MaxMarkdownCharacters), parts[0]!.Segments[0].Content);
        Assert.Equal("a", parts[1]!.Segments[0].Content);
        Assert.Equal(answer, parts[0]!.Segments[0].Content + parts[1]!.Segments[0].Content);
    }

    [Fact]
    public void BuildAnswer_WhenAnswerExceedsTextLimit_TrimsTextButKeepsContent_Slk012()
    {
        var answer = new string('a', 5_000);

        var part = First(SlackMessageFormatter.BuildAnswer(answer, withThreadNote: false));

        Assert.Equal(answer, part.Segments[0].Content); // visible content is never shortened (SLK-012)
        Assert.Equal(new string('a', SlackMessageFormatter.MaxMessageTextCharacters - 3) + "...", part.Text);
    }

    [Fact]
    public void BuildAnswer_WhenEmojiEndsTextAndExceedsLimit_NeverSplitsTheGrapheme_Slk012()
    {
        var answer = new string('x', 3_996) + FamilyEmoji; // just over the trimmed-text length

        var part = First(SlackMessageFormatter.BuildAnswer(answer, withThreadNote: false));

        Assert.Equal(answer, part.Segments[0].Content); // the emoji is kept whole (SLK-012)
        Assert.Equal(new string('x', 3_996) + "...", part.Text); // ... is cut before the emoji, not inside it
    }

    [Fact]
    public void BuildAnswer_WhenOnlyEscapableTextExceedsLimit_TrimsWithoutSplittingAnEscape_Slk012()
    {
        var answer = new string('&', 2_000);

        var part = First(SlackMessageFormatter.BuildAnswer(answer, withThreadNote: false));

        Assert.Equal(answer, part.Segments[0].Content); // the content keeps all the & characters
        Assert.True(part.Text.Length <= SlackMessageFormatter.MaxMessageTextCharacters);
        Assert.EndsWith("...", part.Text);
        Assert.EndsWith("amp;...", part.Text); // the trim lands on a complete escape, never a dangling &… (SLK-012)
    }

    [Fact]
    public void BuildAnswer_WhenAnswerHasChannelMentionAndAmpersand_StripsMentionAndEscapesAmpersand_Slk013()
    {
        var part = First(SlackMessageFormatter.BuildAnswer("Fika & <!channel>", withThreadNote: false));

        Assert.DoesNotContain("<!channel>", part.Segments[0].Content);
        Assert.DoesNotContain("<!channel>", part.Text);
        Assert.Equal("Fika & ", part.Segments[0].Content); // the token is removed, its separator stays (SLK-013)
        Assert.Equal("Fika &amp; ", part.Text);
    }

    [Fact]
    public void BuildAnswer_WhenThreadNoteRequested_AppendsItOnceToEndOfLastPart_Slk010()
    {
        var answer = "Städdag\nTorsdag";
        var note = SlackMessageFormatter.ThreadNoteText;

        var parts = SlackMessageFormatter.BuildAnswer(answer, withThreadNote: true);

        var part = Assert.Single(parts);
        Assert.Equal(answer + "\n" + note, part.Segments[0].Content); // the member sees the note
        Assert.Equal(answer + "\n" + note, part.Text);
        Assert.Equal(1, CountOccurrences(part.Segments[0].Content, note));
    }

    [Fact]
    public void BuildAnswer_WhenThreadNoteRequestedOverTwoParts_PutsItOnlyOnTheLastPart_Slk010()
    {
        var note = SlackMessageFormatter.ThreadNoteText;
        var answer = new string('a', 11_000) + "\n" + new string('b', 2_000);

        var parts = SlackMessageFormatter.BuildAnswer(answer, withThreadNote: true);

        Assert.Equal(2, parts.Count);
        Assert.DoesNotContain(note, parts[0]!.Segments[0].Content);
        Assert.Equal(new string('b', 2_000) + "\n" + note, parts[1]!.Segments[0].Content);
        Assert.Equal(1, parts.Sum(part => CountOccurrences(part.Segments[0].Content, note)));
    }

    [Fact]
    public void BuildAnswer_WhenThreadNoteNotRequested_OmitsIt_Slk010()
    {
        var answer = "Städdag";

        var part = First(SlackMessageFormatter.BuildAnswer(answer, withThreadNote: false));

        Assert.DoesNotContain(SlackMessageFormatter.ThreadNoteText, part.Segments[0].Content);
        Assert.DoesNotContain(SlackMessageFormatter.ThreadNoteText, part.Text);
    }

    [Fact]
    public void BuildReminder_WhenReminderAtSectionLimit_KeepsOneSegment_Slk012()
    {
        var reminder = new string('b', SlackMessageFormatter.MaxSectionCharacters);

        var part = SlackMessageFormatter.BuildReminder(reminder);

        Assert.Equal(SlackMessageSegmentKind.PlainText, Assert.Single(part.Segments).Kind);
        Assert.Equal(reminder, part.Segments[0].Content);
    }

    [Fact]
    public void BuildReminder_WhenReminderJustOverSectionLimit_SplitsIntoTwoSegmentsKeepingWholeText_Slk012()
    {
        var reminder = new string('b', SlackMessageFormatter.MaxSectionCharacters + 1);

        var part = SlackMessageFormatter.BuildReminder(reminder);

        Assert.Equal(2, part.Segments.Count);
        Assert.Equal(new string('b', SlackMessageFormatter.MaxSectionCharacters), part.Segments[0].Content);
        Assert.Equal("b", part.Segments[1].Content);
        Assert.Equal(reminder, string.Concat(part.Segments.Select(segment => segment.Content)));
    }

    [Fact]
    public void BuildReminder_WhenReminderHasSpecialChars_EscapesInOrderInTextButKeepsContent_Slk012()
    {
        var reminder = "a & b < c > d";

        var part = SlackMessageFormatter.BuildReminder(reminder);

        Assert.Equal(reminder, part.Segments[0].Content); // the block content is sent as it should render
        Assert.Equal("a &amp; b &lt; c &gt; d", part.Text); // & first, then < and >, each once (SLK-012)
    }

    [Fact]
    public void BuildReminder_WhenReminderHasHereMention_StripsIt_Slk013()
    {
        var part = SlackMessageFormatter.BuildReminder("Hej <!here>!");

        Assert.DoesNotContain("<!here>", part.Segments[0].Content);
        Assert.DoesNotContain("<!here>", part.Text);
        Assert.Equal("Hej !", part.Segments[0].Content);
        Assert.Equal("Hej !", part.Text);
    }

    private static SlackMessagePart First(IReadOnlyList<SlackMessagePart> parts)
    {
        var part = parts[0];
        return part ?? throw new InvalidOperationException("Expected at least one part.");
    }

    private static int CountOccurrences(string text, string token)
        => text.Split(token, StringSplitOptions.None).Length - 1;
}
