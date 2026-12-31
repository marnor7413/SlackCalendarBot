using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Abstractions;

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
                var errors = options.MissingRequiredKeys()
                    .Select(key => $"Missing required setting 'Calendar:{key}'.")
                    .ToList();
                if (!options.DaysAheadIsValid)
                {
                    errors.Add($"Setting 'Calendar:DaysAhead' must be at least {CalendarOptions.MinDaysAhead}, but was {options.DaysAhead}.");
                }
                if (errors.Count > 0)
                {
                    throw new OptionsValidationException(CalendarOptions.SectionName, typeof(CalendarOptions), errors);
                }
            })
            .ValidateOnStart();

        services.AddSingleton<ICalendarClient, McpCalendarClient>();
        services.AddSingleton<ICalendarConfiguration, CalendarConfiguration>();
        return services;
    }
}
