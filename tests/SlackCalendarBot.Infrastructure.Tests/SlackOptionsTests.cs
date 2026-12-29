using Microsoft.Extensions.Options;
using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Configuration.Validation;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests;

public sealed class SlackOptionsTests
{
    private readonly SlackOptionsValidator _validator = new();

    [Fact]
    public void Validate_WhenOptionsAreValid_ReturnsSuccess()
    {
        var options = new SlackOptions
        {
            BotToken = "xoxb-valid",
            AppToken = "xapp-valid",
            ChannelId = "C12345"
        };

        var result = _validator.Validate(null, options);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(null, "xapp-valid", "C12345", "Slack:BotToken")]
    [InlineData("", "xapp-valid", "C12345", "Slack:BotToken")]
    [InlineData("invalid-prefix", "xapp-valid", "C12345", "Slack:BotToken")]
    [InlineData("xoxb-valid", null, "C12345", "Slack:AppToken")]
    [InlineData("xoxb-valid", "", "C12345", "Slack:AppToken")]
    [InlineData("xoxb-valid", "invalid-prefix", "C12345", "Slack:AppToken")]
    [InlineData("xoxb-valid", "xapp-valid", null, "Slack:ChannelId")]
    [InlineData("xoxb-valid", "xapp-valid", "", "Slack:ChannelId")]
    public void Validate_WhenOptionsAreInvalid_ReturnsFailureWithKeyName(
        string? botToken, string? appToken, string? channelId, string expectedKey)
    {
        var options = new SlackOptions
        {
            BotToken = botToken!,
            AppToken = appToken!,
            ChannelId = channelId!
        };

        var result = _validator.Validate(null, options);

        Assert.False(result.Succeeded);
        Assert.Contains(expectedKey, result.FailureMessage!);
        if (!string.IsNullOrEmpty(botToken)) Assert.DoesNotContain(botToken, result.FailureMessage!);
        if (!string.IsNullOrEmpty(appToken)) Assert.DoesNotContain(appToken, result.FailureMessage!);
        if (!string.IsNullOrEmpty(channelId)) Assert.DoesNotContain(channelId, result.FailureMessage!);
    }
}
