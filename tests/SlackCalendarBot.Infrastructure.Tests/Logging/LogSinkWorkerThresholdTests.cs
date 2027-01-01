using System;
using System.Diagnostics;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Domain.Logging;
using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Logging;
using SlackCalendarBot.Infrastructure.Persistence;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Logging;

public sealed class LogSinkWorkerThresholdTests
{
    private const string Category = "SlackCalendarBot.Infrastructure.Tests.LogSinkWorkerThresholdHandler";
    private static readonly DateTimeOffset When = new(2026, 12, 31, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Persist_LineBelowMinimumLevel_DatabaseIsNeverOpened()
    {
        // Arrange (LOG-002: the default minimum level is warning, so an information line is below it).
        // A batch below the minimum level must be dropped without ever opening a database;
        // the registered context therefore fails the test if the worker reaches it.
        var buffer = new LogLineBuffer();
        var logger = new RecordingLogger();
        var contextResolutions = 0;

        var services = new ServiceCollection();
        services.AddOptions<LogSinkOptions>();
        services.AddScoped<AnnouncementDbContext>(_ =>
        {
            contextResolutions++;
            throw new InvalidOperationException("The worker may only reach the database with a line at or above the minimum level.");
        });
        var provider = services.BuildServiceProvider();
        var worker = new LogSinkWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            buffer,
            provider.GetRequiredService<IOptionsMonitor<LogSinkOptions>>(),
            logger);

        // Act
        await worker.StartAsync(TestContext.Current.CancellationToken);
        buffer.TryAdd(new LogLine(When, LogLevel.Information, Category, "Info message", null));
        await WaitForBatchDecisionAsync(worker, buffer, logger);

        // Assert: the line was below the minimum level, so dropping it must not cost a database call.
        Assert.Equal(0, contextResolutions);
    }

    private static async Task WaitForBatchDecisionAsync(LogSinkWorker worker, LogLineBuffer buffer, RecordingLogger logger)
    {
        var stopwatch = Stopwatch.StartNew();

        // The worker logs once it has decided on the batch: either the dropped-line count
        // (when the batch is below the minimum level) or the failure it could not drop.
        while (!logger.AnyEventRecorded)
        {
            if (stopwatch.Elapsed > DrainTimeout)
            {
                Assert.Fail($"Expected the worker to decide on the batch within {DrainTimeout}.");
            }

            await Task.Delay(25);
        }

        buffer.Complete();
        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    private sealed class RecordingLogger : ILogger<LogSinkWorker>
    {
        private int _recordedEvents;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => NullScope.Instance;

        public IDisposable? BeginScope<TState>(TState state, Func<TState, string>? formatState)
            => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel)
            => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string>? formatter)
        {
            Interlocked.Increment(ref _recordedEvents);
        }

        public bool AnyEventRecorded
            => Volatile.Read(ref _recordedEvents) > 0;

        private sealed class NullScope : IDisposable
        {
            public static NullScope Instance { get; } = new();

            public void Dispose()
            {
            }
        }
    }
}
