using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Configuration.Validation;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests;

public sealed class AnnouncementsOptionsTests
{
    private readonly AnnouncementsOptionsValidator _validator = new();

    private static AnnouncementsOptions Defaults() => new();

    [Fact]
    public void Defaults_PollIntervalIsTwentyMinutesAndPreviewIsTwentyEightDays()
    {
        var options = Defaults();

        Assert.Equal(TimeSpan.FromMinutes(20), options.PollInterval);
        Assert.Equal(28, options.PreviewDays);
    }

    [Fact]
    public void Validate_WhenOptionsAreValid_ReturnsSuccess()
    {
        var result = _validator.Validate(null, Defaults());

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-60)]
    public void Validate_WhenPollIntervalIsNotPositive_ReturnsFailureWithKeyName(int seconds)
    {
        var options = Defaults() with { PollInterval = TimeSpan.FromSeconds(seconds) };

        var result = _validator.Validate(null, options);

        Assert.False(result.Succeeded);
        Assert.Contains("Announcements:PollInterval", result.FailureMessage!);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-7)]
    public void Validate_WhenPreviewDaysIsLessThanOne_ReturnsFailureWithKeyName(int previewDays)
    {
        var options = Defaults() with { PreviewDays = previewDays };

        var result = _validator.Validate(null, options);

        Assert.False(result.Succeeded);
        Assert.Contains("Announcements:PreviewDays", result.FailureMessage!);
    }
}
