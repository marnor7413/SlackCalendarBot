using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.HandleSlackMessage;
using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Configuration.Validation;
using SlackCalendarBot.Infrastructure.Slack;
using SlackNet;
using SlackNet.Events;

namespace SlackCalendarBot.Infrastructure.Extensions;

public static class SlackInfrastructureExtensions
{
    public static IServiceCollection AddSlackInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SlackOptions>()
            .Bind(configuration.GetSection(SlackOptions.Section))
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<SlackOptions>, SlackOptionsValidator>();

        services.AddSingleton<ISlackConfiguration, SlackConfiguration>();
        services.AddSingleton<IMessageIdempotencyService, MessageIdempotencyService>();
        services.AddSingleton<SlackClient>();
        services.AddSingleton<HandleSlackMessageUseCase>();

        services.AddSingleton<IEventHandler<AppMention>, SlackMentionHandler>();
        services.AddSingleton<IEventHandler<MessageEvent>, SlackMessageHandler>();

        return services;
    }
}
