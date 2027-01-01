using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents.Persistence;
using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Configuration.Validation;
using SlackCalendarBot.Infrastructure.Logging;
using SlackCalendarBot.Infrastructure.Persistence;
using SlackCalendarBot.Infrastructure.Persistence.Repositories;

namespace SlackCalendarBot.Infrastructure.Extensions;

public static class AnnouncementInfrastructureExtensions
{
    public static IServiceCollection AddAnnouncementInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AnnouncementsOptions>()
            .Bind(configuration.GetSection(AnnouncementsOptions.Section))
            .ValidateOnStart();

        services.AddOptions<LogSinkOptions>()
            .Bind(configuration.GetSection(LogSinkOptions.Section))
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<AnnouncementsOptions>, AnnouncementsOptionsValidator>();

        var connectionString = configuration.GetConnectionString("SlackCalendarBot");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'SlackCalendarBot' is missing. Please set ConnectionStrings:SlackCalendarBot in configuration or ConnectionStrings__SlackCalendarBot in environment variables.");
        }

        services.AddDbContext<AnnouncementDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddScoped<ISentReminderRepository, SentReminderRepository>();

        // LOG-001: only the bot's own log categories are stored (the sink filters).
        // LOG-004: the minimum level comes from the LogSink configuration section, re-read on every write.
        // The provider only buffers the rows; LogSinkWorker persists them, so a database
        // failure can never stop Slack's reply path.
        var logLineBuffer = new LogLineBuffer();
        services.AddSingleton(logLineBuffer);

        // Registering the provider directly means the Infrastructure project stays free of
        // the Microsoft.Extensions.Logging package; the Application Services logger factory
        // picks up every registered ILoggerProvider.
        services.AddSingleton<ILoggerProvider>(new LogSinkProvider(TimeProvider.System, logLineBuffer));

        return services;
    }
}
