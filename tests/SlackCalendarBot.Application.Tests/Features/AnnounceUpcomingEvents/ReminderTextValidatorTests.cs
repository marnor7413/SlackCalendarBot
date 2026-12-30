using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Domain.Events;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.AnnounceUpcomingEvents;

public class ReminderTextValidatorTests
{
    private const int MaxCharacters = 300;

    private static ReminderFacts Facts()
    {
        return new()
        {
            Type = ReminderType.SevenDays,
            Title = "Städdag",
            WeekdayDate = "måndag 11 jan",
            Time = "kl. 18:00–20:00",
            Place = "Föreningshuset"
        };
    }

    [Fact]
    public void IsAcceptable_WhenTextKeepsAllStoredFacts_Accepts_Ann006()
    {
        var text = "Hej alla! Städdag är schemalagd till måndag 11 jan, kl. 18:00–20:00. Vi ses i Föreningshuset.";

        Assert.True(ReminderTextValidator.IsAcceptable(Facts(), text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenTitleIsMissing_Rejects_Ann006()
    {
        var text = "Påminnelse: måndag 11 jan, kl. 18:00–20:00 i Föreningshuset.";

        Assert.False(ReminderTextValidator.IsAcceptable(Facts(), text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenWeekdayOrDateIsMissing_Rejects_Ann006()
    {
        var text = "Städdag, kl. 18:00–20:00 i Föreningshuset.";

        Assert.False(ReminderTextValidator.IsAcceptable(Facts(), text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenTimeIsMissing_Rejects_Ann006()
    {
        var text = "Städdag på måndag 11 jan i Föreningshuset.";

        Assert.False(ReminderTextValidator.IsAcceptable(Facts(), text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenPlaceIsMissing_Rejects_Ann006()
    {
        var text = "Städdag på måndag 11 jan, kl. 18:00–20:00.";

        Assert.False(ReminderTextValidator.IsAcceptable(Facts(), text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenRegistrationDeadlineDateIsMissing_Rejects_Ann006()
    {
        var facts = new ReminderFacts
        {
            Type = ReminderType.RegistrationSevenDays,
            Title = "Städdag",
            WeekdayDate = "måndag 18 jan"
        };
        var text = "Minnen: anmäl dig till Städdag." + new string(' ', 40);

        Assert.False(ReminderTextValidator.IsAcceptable(facts, text, MaxCharacters));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void IsAcceptable_WhenTextIsEmpty_Rejects_Ann013(string? text)
    {
        Assert.False(ReminderTextValidator.IsAcceptable(Facts(), text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenTextExceedsMaxCharacters_Rejects_Ann013()
    {
        var text = "Städdag, måndag 11 jan, kl. 18:00–20:00, Föreningshuset. " + new string('x', MaxCharacters);

        Assert.False(ReminderTextValidator.IsAcceptable(Facts(), text, MaxCharacters));
    }

    [Fact]
    public void IsAcceptable_WhenTextEqualsMaxCharacters_Accepts_Ann013()
    {
        var start = "Städdag, måndag 11 jan, kl. 18:00–20:00, Föreningshuset. ";
        var text = start + new string('x', MaxCharacters - start.Length);
        Assert.Equal(MaxCharacters, text.Length);

        Assert.True(ReminderTextValidator.IsAcceptable(Facts(), text, MaxCharacters));
    }
}
