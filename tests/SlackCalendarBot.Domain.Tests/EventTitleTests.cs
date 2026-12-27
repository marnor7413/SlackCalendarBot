using Xunit;

namespace SlackCalendarBot.Domain.Tests;

public sealed class EventTitleTests
{
    [Fact]
    public void Initialize_ValidText_TrimsWhitespace()
    {
        string input = "  Team meeting  ";

        EventTitle title = new(input);

        Assert.Equal("Team meeting", title.Text);
    }

    [Fact]
    public void Initialize_EmptyText_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new EventTitle(string.Empty));
    }

    [Fact]
    public void Initialize_WhitespaceOnlyText_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new EventTitle("   \t\n  "));
    }

    [Fact]
    public void Initialize_NullText_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new EventTitle(null));
    }

    [Fact]
    public void Initialize_EquivalentTexts_AreEqual()
    {
        EventTitle padded = new("  Team meeting  ");
        EventTitle unpadded = new("Team meeting");

        Assert.Equal(unpadded, padded);
    }
}
