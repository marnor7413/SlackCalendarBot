using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.ClientModel;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;
using SlackCalendarBot.Application.Features.ComposeConversationAnswer;
using SlackCalendarBot.Infrastructure.Calendars;
using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Configuration.Validation;
using SlackCalendarBot.Infrastructure.Llm;

namespace SlackCalendarBot.Infrastructure.Extensions;

public static class LlmInfrastructureExtensions
{
    public static IServiceCollection AddLlmInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LlmOptions>()
            .Bind(configuration.GetSection(LlmOptions.Section))
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<LlmOptions>, LlmOptionsValidator>();

        services.AddSingleton<IChatClient>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<LlmOptions>>().Value;
            // Ollama's OpenAI-compatible endpoint ignores the API key, but the client requires a non-empty one.
            var credential = new ApiKeyCredential("ollama");
            return new OpenAI.OpenAIClient(credential, new OpenAI.OpenAIClientOptions
            {
                Endpoint = new Uri(options.Endpoint)
            })
            .GetChatClient(options.Model)
            .AsIChatClient();
        });

        services.AddSingleton<IReminderTextComposer, LlmReminderTextComposer>();
        services.AddSingleton(provider =>
        {
            var calendarOptions = provider.GetRequiredService<IOptions<CalendarOptions>>().Value;
            return new DateMathTool(TimeZoneInfo.FindSystemTimeZoneById(calendarOptions.TimeZone));
        });
        services.AddSingleton<IConversationAnswerComposer, LlmConversationAnswerComposer>();

        return services;
    }
}
