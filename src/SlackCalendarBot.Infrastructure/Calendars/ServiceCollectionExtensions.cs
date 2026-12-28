using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Ports;

namespace SlackCalendarBot.Infrastructure.Calendars;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddGoogleCalendarInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<CalendarOptions>()
            .Bind(configuration.GetSection(CalendarOptions.SectionName))
            .PostConfigure(options =>
            {
                var missing = options.MissingRequiredKeys();
                if (missing.Count > 0)
                {
                    throw new OptionsValidationException(
                        CalendarOptions.SectionName,
                        typeof(CalendarOptions),
                        missing.Select(key => $"Missing required setting 'Calendar:{key}'."));
                }
            })
            .ValidateOnStart();

        services.AddSingleton<ICalendarClient, McpCalendarClient>();
        return services;
    }
}
