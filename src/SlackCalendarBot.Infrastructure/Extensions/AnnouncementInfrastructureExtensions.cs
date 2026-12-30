using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents.Persistence;
using SlackCalendarBot.Infrastructure.Persistence;
using SlackCalendarBot.Infrastructure.Persistence.Repositories;

namespace SlackCalendarBot.Infrastructure.Extensions;

public static class AnnouncementInfrastructureExtensions
{
    public static IServiceCollection AddAnnouncementInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("SlackCalendarBot");
        if (string.IsNullOrEmpty(connectionString))
        {
            throw new InvalidOperationException("Connection string 'SlackCalendarBot' is missing. Please set ConnectionStrings:SlackCalendarBot in configuration or ConnectionStrings__SlackCalendarBot in environment variables.");
        }

        services.AddDbContext<AnnouncementDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddScoped<ISentReminderRepository, SentReminderRepository>();

        return services;
    }
}
