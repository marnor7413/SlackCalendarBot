using Microsoft.Extensions.Logging;
using SlackCalendarBot.Infrastructure.Logging;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Logging;

public sealed class LogLineFilterTests
{
    [Theory]
    [InlineData("SlackCalendarBot.Application.Features.HandleSlackMessage.HandleSlackMessage")]
    [InlineData("SlackCalendarBot.Infrastructure.Logging.LogSinkWorker")]
    public void IsOwnedCategory_BotOwnCategory_IsOwned(string category)
    {
        // LOG-001: only the bot's own log categories may be stored.
        Assert.True(LogLineFilter.IsOwnedCategory(category));
    }

    [Theory]
    [InlineData("SlackNet.SlackClient")]
    [InlineData("Microsoft.AspNetCore.Hosting.Diagnostics")]
    [InlineData("")]
    public void IsOwnedCategory_ForeignCategory_IsNotOwned(string category)
    {
        // LOG-001: SlackNet and the framework must never enter the stored log.
        Assert.False(LogLineFilter.IsOwnedCategory(category));
    }

    [Theory]
    [InlineData("SlackCalendarBot.Infrastructure.Logging.LogSinkWorker")]
    [InlineData("SlackCalendarBot.Infrastructure.Logging.LogSinkProvider")]
    [InlineData("SlackCalendarBot.Infrastructure.Logging.LogLineBuffer")]
    public void IsSinkCategory_SinkCategory_IsSink(string category)
    {
        // LOG-003: the sink's own diagnostics must stay console-only.
        Assert.True(LogLineFilter.IsSinkCategory(category));
    }

    [Theory]
    [InlineData("SlackCalendarBot.Application.Features.HandleSlackMessage.HandleSlackMessage")]
    [InlineData("SlackCalendarBot.Infrastructure.Slack.SlackMessageHandler")]
    [InlineData("SlackCalendarBot.Host.Program")]
    [InlineData("SlackNet.SlackClient")]
    [InlineData("")]
    public void IsSinkCategory_NonSinkCategory_IsNotSink(string category)
    {
        // LOG-003: every owned category except the sink's own must remain capturable.
        Assert.False(LogLineFilter.IsSinkCategory(category));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Verbose")]
    public void ResolveThreshold_MissingOrUnknownValue_FallsBackToWarning(string? value)
    {
        // LOG-002: a value that is missing or not a known level falls back to warning.
        Assert.Equal(LogLevel.Warning, LogLineFilter.ResolveThreshold(value));
    }

    [Theory]
    [InlineData("Information", LogLevel.Information)]
    [InlineData("warning", LogLevel.Warning)]
    [InlineData("Error", LogLevel.Error)]
    [InlineData("None", LogLevel.None)]
    public void ResolveThreshold_KnownLevel_ReturnsLevel(string value, LogLevel expected)
    {
        Assert.Equal(expected, LogLineFilter.ResolveThreshold(value));
    }

    [Fact]
    public void ShouldStore_OwnCategoryAtOrAboveThreshold_IsStored()
    {
        Assert.True(LogLineFilter.ShouldStore("SlackCalendarBot.Host.Program", LogLevel.Error, LogLevel.Warning));
    }

    [Fact]
    public void ShouldStore_OwnCategoryBelowThreshold_IsNotStored()
    {
        Assert.False(LogLineFilter.ShouldStore("SlackCalendarBot.Host.Program", LogLevel.Information, LogLevel.Warning));
    }

    [Fact]
    public void ShouldStore_ForeignCategoryAboveThreshold_IsNotStored()
    {
        // LOG-001 wins over the level: a foreign category is never stored.
        Assert.False(LogLineFilter.ShouldStore("SlackNet.SlackClient", LogLevel.Critical, LogLevel.Warning));
    }

    [Fact]
    public void ShouldStore_SinkCategoryAboveThreshold_IsNotStored()
    {
        // LOG-003 wins over the level: the sink's own diagnostics are never stored.
        Assert.False(LogLineFilter.ShouldStore("SlackCalendarBot.Infrastructure.Logging.LogSinkWorker", LogLevel.Critical, LogLevel.Warning));
    }
}
