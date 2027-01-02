using Microsoft.Extensions.Logging;
using SlackNet;
using SlackNet.Events;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.HandleSlackMessage;
using SlackCalendarBot.Application.Messages;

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
                // A top-level mention is its own thread anchor, so a slow-answer notice posted for it
                // must go to the same place the reply below would (SLK-009)
                ThreadId: appMention.ThreadTs ?? appMention.Ts,
                Text: appMention.Text);

            var response = await _useCase.ExecuteAsync(request, CancellationToken.None);

            // SLK-004: the use case may already have put the answer into Slack (SLK-009 slow path),
            // in which case sending it again would be a duplicate
            if (response.ShouldReply && !response.HandlerMustNotSend)
            {
                _logger.LogInformation("SlackMentionHandler: Decided to reply to mention in {Channel}", appMention.Channel);
                // The reply is always composed text (SLK-004) and, being LLM output, renders as Markdown (LLM-014)
                var text = response.Text!;
                await _slackClient.SendMessageAsync(
                    appMention.Channel,
                    new SlackMessagePart
                    {
                        Text = text,
                        Segments = [new SlackMessageSegment { Kind = SlackMessageSegmentKind.Markdown, Content = text }]
                    },
                    response.ReplyInThread ? (appMention.ThreadTs ?? appMention.Ts) : null);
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