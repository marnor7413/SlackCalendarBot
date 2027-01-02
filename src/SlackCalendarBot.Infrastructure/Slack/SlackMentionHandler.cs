using Microsoft.Extensions.Logging;
using SlackNet;
using SlackNet.Events;
using SlackCalendarBot.Application.Features.HandleSlackMessage;

namespace SlackCalendarBot.Infrastructure.Slack;

public sealed class SlackMentionHandler : IEventHandler<AppMention>
{
    private readonly HandleSlackMessageUseCase _useCase;
    private readonly ILogger<SlackMentionHandler> _logger;

    public SlackMentionHandler(HandleSlackMessageUseCase useCase, ILogger<SlackMentionHandler> logger)
    {
        _useCase = useCase;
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
                // A top-level mention is its own thread anchor, so a slow-answer notice posted for it
                // must go to the same place the reply below would (SLK-009)
                ThreadId: appMention.ThreadTs ?? appMention.Ts,
                Text: appMention.Text);

            var response = await _useCase.ExecuteAsync(request, CancellationToken.None);

            // The use case sends every answer and notice itself (SLK-004); the handler only logs
            if (response.ShouldReply)
            {
                _logger.LogInformation("SlackMentionHandler: Decided to reply to mention in {Channel}", appMention.Channel);
            }
            else
            {
                _logger.LogInformation("SlackMentionHandler: Decided not to reply to mention in {Channel}", appMention.Channel);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SlackMentionHandler: Error handling app_mention {MessageId}", $"{appMention.Channel}-{appMention.Ts}");
        }
    }
}
