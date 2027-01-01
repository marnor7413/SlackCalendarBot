using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using SlackCalendarBot.Domain.Logging;
using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Logging;
using SlackCalendarBot.Infrastructure.Persistence;
using SlackCalendarBot.Infrastructure.Tests.Persistence;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Logging;

public sealed class LogSinkWorkerTests : MsSqlTestBase
{
    private const string Category = "SlackCalendarBot.Infrastructure.Tests.LogSinkWorkerHandler";
    private static readonly DateTimeOffset When = new(2026, 12, 31, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Persist_DefaultMinimumLevel_StoresWarningAndError()
    {
        // Arrange (LOG-004: the default minimum level is warning)
        using var _ = await CreateDbContextAsync();

        var options = await CreateDbContextOptionsAsync();
        var buffer = new LogLineBuffer();
        var worker = CreateWorker(options, buffer, LogLevel.Warning);
        var exception = new Exception("boom");

        // Act
        await StartAndEnqueueAsync(worker, buffer, new LogLine[]
        {
            new LogLine(When, LogLevel.Information, Category, "Info message", null),
            new LogLine(When, LogLevel.Warning, Category, "Warning message", null),
            new LogLine(When, LogLevel.Error, Category, "Error message", exception.ToString())
        });
        var entries = await WaitForStoredEntriesAsync(worker, buffer, options, expectedCount: 2);

        // Assert: the informational line is dropped, warning and error are persisted (LOG-004).
        Assert.All(entries, entry => Assert.NotEqual(Guid.Empty, entry.Id));
        Assert.All(entries, entry => Assert.Equal(When, entry.RecordedAtUtc));

        var warning = entries.Single(entry => entry.Level == (int)LogLevel.Warning);
        Assert.Null(warning.Details);

        var error = entries.Single(entry => entry.Level == (int)LogLevel.Error);
        Assert.Equal(exception.ToString(), error.Details);
    }

    [Fact]
    public async Task Persist_InformationMinimumLevel_AlsoStoresInformation()
    {
        // Arrange (LOG-004: the owner has set Information as the minimum level in the LogSink section)
        using var _ = await CreateDbContextAsync();

        var options = await CreateDbContextOptionsAsync();
        var buffer = new LogLineBuffer();
        var worker = CreateWorker(options, buffer, LogLevel.Information);

        // Act
        await StartAndEnqueueAsync(worker, buffer, new LogLine[]
        {
            new LogLine(When, LogLevel.Information, Category, "Info message", null),
            new LogLine(When, LogLevel.Warning, Category, "Warning message", null)
        });
        var entries = await WaitForStoredEntriesAsync(worker, buffer, options, expectedCount: 2);

        // Assert: at the stored level the informational line is persisted as well.
        Assert.All(entries, entry => Assert.NotEqual(Guid.Empty, entry.Id));

        var info = entries.Single(entry => entry.Level == (int)LogLevel.Information);
        Assert.Equal("Info message", info.Message);
    }

    private static LogSinkWorker CreateWorker(
        DbContextOptions<AnnouncementDbContext> options,
        LogLineBuffer buffer,
        LogLevel minimumLevel)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => new AnnouncementDbContext(options));
        var optionsMonitor = Substitute.For<IOptionsMonitor<LogSinkOptions>>();
        optionsMonitor.CurrentValue.Returns(new LogSinkOptions { MinimumLevel = minimumLevel });
        services.AddSingleton<IOptionsMonitor<LogSinkOptions>>(optionsMonitor);
        var provider = services.BuildServiceProvider();
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

        // The container exposes IServiceScopeFactory, so the worker opens a scope per write.
        return new LogSinkWorker(
            scopeFactory,
            buffer,
            provider.GetRequiredService<IOptionsMonitor<LogSinkOptions>>(),
            NullLogger<LogSinkWorker>.Instance);
    }

    private static async Task StartAndEnqueueAsync(LogSinkWorker worker, LogLineBuffer buffer, LogLine[] lines)
    {
        await worker.StartAsync(TestContext.Current.CancellationToken);
        foreach (var line in lines)
        {
            buffer.TryAdd(line);
        }
    }

    private static async Task<IReadOnlyList<LogEntry>> WaitForStoredEntriesAsync(
        LogSinkWorker worker,
        LogLineBuffer buffer,
        DbContextOptions<AnnouncementDbContext> options,
        int expectedCount)
    {
        var stopwatch = Stopwatch.StartNew();

        // Poll the database until the worker has flushed, or the wait times out.
        while (await CountStoredEntriesAsync(options) < expectedCount)
        {
            if (stopwatch.Elapsed > DrainTimeout)
            {
                Assert.Fail($"Expected {expectedCount} stored log entry(ies) within {DrainTimeout}.");
            }

            await Task.Delay(50);
        }

        buffer.Complete();
        await worker.StopAsync(TestContext.Current.CancellationToken);
        return await ReadStoredEntriesAsync(options);
    }

    private static async Task<int> CountStoredEntriesAsync(DbContextOptions<AnnouncementDbContext> options)
    {
        await using var context = new AnnouncementDbContext(options);
        return await context.LogEntries.CountAsync();
    }

    private static async Task<IReadOnlyList<LogEntry>> ReadStoredEntriesAsync(
        DbContextOptions<AnnouncementDbContext> options)
    {
        await using var context = new AnnouncementDbContext(options);
        return await context.LogEntries.AsNoTracking()
            .OrderBy(entry => entry.Level)
            .ToListAsync();
    }
}
