using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;
using SlackCalendarBot.Infrastructure.Calendars;
using SlackCalendarBot.Infrastructure.Configuration;

namespace SlackCalendarBot.Host.Features.Announcements;

/// <summary>
/// Runs the announcement cycles (ANN-001): one immediately at startup, then every
/// <see cref="AnnouncementsOptions.PollInterval"/> until the host stops. A failed cycle is
/// logged and the next poll retries the reminder (ANN-010), so one bad poll can never stop
/// the reminder service.
/// </summary>
public sealed class AnnouncementsWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<AnnouncementsOptions> _announcementsOptions;
    private readonly IOptions<CalendarOptions> _calendarOptions;
    private readonly ILogger<AnnouncementsWorker> _logger;

    public AnnouncementsWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<AnnouncementsOptions> announcementsOptions,
        IOptions<CalendarOptions> calendarOptions,
        ILogger<AnnouncementsWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _announcementsOptions = announcementsOptions;
        _calendarOptions = calendarOptions;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunCycleAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // The host is shutting down; exit quietly instead of logging a shutdown as an error.
                break;
            }
            catch (Exception ex)
            {
                // ANN-010: a missed reminder is retried at the next poll, so the loop must survive a failed cycle.
                _logger.LogError(ex, "The announcement cycle failed; it will be retried at the next poll.");
            }

            await Task.Delay(_announcementsOptions.Value.PollInterval, stoppingToken);
        }
    }

    private async Task RunCycleAsync(CancellationToken stoppingToken)
    {
        // SendAnnouncements depends on the scoped sent-reminder repository, so each cycle
        // resolves it from its own scope.
        await using var scope = _scopeFactory.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<SendAnnouncements>();
        await sender.ExecuteAsync(
            _calendarOptions.Value.CalendarId,
            _announcementsOptions.Value.PreviewDays,
            _calendarOptions.Value.TimeZone,
            stoppingToken);
    }
}
