using System;
using Microsoft.Extensions.Logging;
using SlackCalendarBot.Infrastructure.Logging;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Logging;

public sealed class LogSinkProviderTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 31, 10, 0, 0, TimeSpan.Zero);

    private static (LogLineBuffer Buffer, LogSinkProvider Provider) CreateProvider()
    {
        var buffer = new LogLineBuffer();
        var provider = new LogSinkProvider(new FixedTimeProvider(FixedNow), buffer);
        return (buffer, provider);
    }

    [Fact]
    public void Log_OwnCategory_LogIsEnqueuedWithTimestampAndExceptionDetails()
    {
        // Arrange
        var (buffer, provider) = CreateProvider();
        var logger = provider.CreateLogger("SlackCalendarBot.Infrastructure.Slack.SlackMessageHandler");

        // Act
        logger.LogError(new Exception("boom"), "Replying to channel {ChannelId} failed", "C0ABC");

        // Assert (LOG-001: our own category enters the stored log)
        Assert.True(buffer.Reader.TryRead(out var line));
        Assert.Equal(FixedNow, line.RecordedAtUtc);
        Assert.Equal(LogLevel.Error, line.Level);
        Assert.Equal("SlackCalendarBot.Infrastructure.Slack.SlackMessageHandler", line.Category);
        Assert.Equal("Replying to channel C0ABC failed", line.Message);
        Assert.NotNull(line.Details);
        Assert.Contains("boom", line.Details);
        Assert.False(buffer.Reader.TryRead(out var _));
    }

    [Fact]
    public void Log_ForeignCategory_LogIsNotEnqueued()
    {
        // Arrange
        var (buffer, provider) = CreateProvider();
        var logger = provider.CreateLogger("SlackNet.SlackClient");

        // Act (LOG-001: SlackNet logs must never enter the stored log)
        logger.LogWarning("Socket connection lost");

        // Assert
        Assert.False(buffer.Reader.TryRead(out var _));
    }

    [Theory]
    [InlineData("SlackCalendarBot.Infrastructure.Logging.LogSinkWorker")]
    [InlineData("SlackCalendarBot.Infrastructure.Logging.LogSinkProvider")]
    [InlineData("SlackCalendarBot.Infrastructure.Logging.LogLineBuffer")]
    public void Log_SinkCategory_LogIsNotEnqueued(string category)
    {
        // Arrange (LOG-003: the sink's own diagnostics stay console-only and never re-enter the buffer)
        var (buffer, provider) = CreateProvider();
        var logger = provider.CreateLogger(category);

        // Act: the line that caused the self-loop — a "Dropped N log line(s)" below the stored minimum level.
        logger.LogInformation("Dropped {DroppedCount} log line(s) below the stored minimum level (LOG-002)", 1);

        // Assert
        Assert.False(buffer.Reader.TryRead(out var _));
    }

    [Fact]
    public void Log_WithoutFormatter_StateTextIsEnqueued()
    {
        // Arrange
        var (buffer, provider) = CreateProvider();
        var logger = provider.CreateLogger("SlackCalendarBot.Infrastructure.Calendars.McpCalendarClient");

        // Act
        logger.LogWarning("Calendar call timed out");

        // Assert
        Assert.True(buffer.Reader.TryRead(out var line));
        Assert.Equal("Calendar call timed out", line.Message);
        Assert.Null(line.Details);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FixedTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return _utcNow;
        }
    }
}
