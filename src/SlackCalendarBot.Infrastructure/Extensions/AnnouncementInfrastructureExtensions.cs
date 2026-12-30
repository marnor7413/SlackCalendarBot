using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents.Persistence;
using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Configuration.Validation;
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

        services.AddSingleton<IValidateOptions<AnnouncementsOptions>, AnnouncementsOptionsValidator>();

        var connectionString = configuration.GetConnectionString("SlackCalendarBot");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'SlackCalendarBot' is missing. Please set ConnectionStrings:SlackCalendarBot in configuration or ConnectionStrings__SlackCalendarBot in environment variables.");
        }

        services.AddDbContext<AnnouncementDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddScoped<ISentReminderRepository, SentReminderRepository>();

        return services;
    }
}
