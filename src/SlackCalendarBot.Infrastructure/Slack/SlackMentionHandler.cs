using Microsoft.Extensions.Logging;
using SlackNet;
using SlackNet.Events;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.HandleSlackMessage;

namespace SlackCalendarBot.Infrastructure.Slack;

public sealed class SlackMentionHandler : IEventHandler<AppMention>
{
    private readonly HandleSlackMessageUseCase _useCase;
    private readonly ISlackClient _slackClient;
    private readonly ILogger<SlackMentionHandler> _logger;

    public SlackMentionHandler(HandleSlackMessageUseCase useCase, ISlackClient slackClient, ILogger<SlackMentionHandler> logger)
    {
        _useCase = useCase;
        _slackClient = slackClient;
        _logger = logger;
        _logger.LogInformation("SlackMentionHandler: Constructor called");
    }

    public async Task Handle(AppMention appMention)
    {
        try
        {
            _logger.LogInformation("SlackMentionHandler: Received mention in channel {Channel} from user {User}, Ts: {Ts}",
                appMention.Channel, appMention.User, appMention.Ts);

            var request = new HandleSlackMessageRequest(
                MessageId: $"{appMention.Channel}-{appMention.Ts}",
                SenderId: appMention.User,
                IsBot: false, // AppMention is typically from users
                ChannelId: appMention.Channel,
                IsPrivateMessage: false,
                IsMention: true,
                ThreadId: appMention.ThreadTs,
                Text: appMention.Text);

            var response = await _useCase.ExecuteAsync(request, CancellationToken.None);

            if (response.ShouldReply)
            {
                _logger.LogInformation("SlackMentionHandler: Decided to reply to mention in {Channel}", appMention.Channel);
                await _slackClient.SendMessageAsync(
                    appMention.Channel,
                    response.Text!,
                    response.ReplyInThread ? (appMention.ThreadTs ?? appMention.Ts) : null);
            }
            else
            {
                _logger.LogInformation("SlackMentionHandler: Decided not to reply to mention in {Channel}", appMention.Channel);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SlackMentionHandler: Error handling app_mention");
        }
    }
}