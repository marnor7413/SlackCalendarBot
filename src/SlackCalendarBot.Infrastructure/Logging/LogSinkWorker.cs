using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Domain.Logging;
using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Persistence;

namespace SlackCalendarBot.Infrastructure.Logging;

/// <summary>
/// Persists the bot's own log entries (LOG-001) from the <see cref="LogLineBuffer"/> to
/// the database, in batches for each burst of lines. The minimum level (LOG-002) comes
/// from the LogSink configuration section and is re-read on every write, so the owner
/// can raise or lower it while the bot runs. Lines below the minimum level are dropped
/// without touching the database. A failed write drops the batch and logs the failure —
/// a lost log is acceptable, a stalled bot is not.
/// </summary>
public sealed class LogSinkWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly LogLineBuffer _buffer;
    private readonly IOptionsMonitor<LogSinkOptions> _options;
    private readonly ILogger<LogSinkWorker> _logger;

    public LogSinkWorker(
        IServiceScopeFactory scopeFactory,
        LogLineBuffer buffer,
        IOptionsMonitor<LogSinkOptions> options,
        ILogger<LogSinkWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _buffer = buffer;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (await _buffer.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
        {
            var lines = ReadAvailableLines();

            if (lines.Count == 0)
            {
                continue;
            }

            try
            {
                var stored = await PersistAsync(lines, stoppingToken);
                if (stored < lines.Count)
                {
                    _logger.LogInformation(
                        "Dropped {DroppedCount} log line(s) below the minimum level (LOG-002)",
                        lines.Count - stored);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to store {Count} log line(s); the batch was dropped (LOG-001)",
                    lines.Count);
            }
        }
    }

    private List<LogLine> ReadAvailableLines()
    {
        var lines = new List<LogLine>();

        while (_buffer.Reader.TryRead(out var line))
        {
            lines.Add(line);
        }

        return lines;
    }

    private async Task<int> PersistAsync(List<LogLine> lines, CancellationToken cancellationToken)
    {
        var threshold = _options.CurrentValue.MinimumLevel;

        var entries = lines
            .Where(line => line.Level >= threshold)
            .Select(line => new LogEntry
            {
                Id = Guid.NewGuid(),
                Level = (int)line.Level,
                Category = line.Category,
                Message = line.Message,
                Details = line.Details,
                RecordedAtUtc = line.RecordedAtUtc
            })
            .ToList();

        if (entries.Count == 0)
        {
            return 0;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AnnouncementDbContext>();

        context.LogEntries.AddRange(entries);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return entries.Count;
    }
}
