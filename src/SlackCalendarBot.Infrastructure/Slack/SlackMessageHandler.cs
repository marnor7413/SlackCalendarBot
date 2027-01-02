using Microsoft.Extensions.Logging;
using SlackNet;
using SlackNet.Events;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.HandleSlackMessage;
using SlackCalendarBot.Application.Messages;

namespace SlackCalendarBot.Infrastructure.Slack;

public sealed class SlackMessageHandler : IEventHandler<MessageEvent>
{
    private readonly HandleSlackMessageUseCase _useCase;
    private readonly ISlackClient _slackClient;
    private readonly ILogger<SlackMessageHandler> _logger;

    public SlackMessageHandler(HandleSlackMessageUseCase useCase, ISlackClient slackClient, ILogger<SlackMessageHandler> logger)
    {
        _useCase = useCase;
        _slackClient = slackClient;
        _logger = logger;
        _logger.LogInformation("SlackMessageHandler: Constructor called");
    }

    public async Task Handle(MessageEvent messageEvent)
    {
        try
        {
            _logger.LogInformation("SlackMessageHandler: Received message in channel {Channel} from user {User}, Ts: {Ts}",
                messageEvent.Channel, messageEvent.User, messageEvent.Ts);
            // Ignore messages from bots or the bot itself (SLK-005)
            if (messageEvent.BotId != null)
            {
                _logger.LogInformation("SlackMessageHandler: Ignoring message from bot {BotId}", messageEvent.BotId);
                return;
            }

            // Only process private messages (IMs) as mentions are handled by AppMention
            if (messageEvent.ChannelType != "im")
            {
                _logger.LogInformation("SlackMessageHandler: Ignoring non-IM message (Type: {Type})", messageEvent.ChannelType);
                return;
            }

            var request = new HandleSlackMessageRequest(
                MessageId: $"{messageEvent.Channel}-{messageEvent.Ts}",
                SenderId: messageEvent.User,
                IsBot: false,
                ChannelId: messageEvent.Channel,
                IsPrivateMessage: true,
                IsMention: false,
                ThreadId: messageEvent.ThreadTs,
                Text: messageEvent.Text);

            var response = await _useCase.ExecuteAsync(request, CancellationToken.None);

            // SLK-004: the use case may already have put the answer into Slack (SLK-009 slow path),
            // in which case sending it again would be a duplicate
            if (response.ShouldReply && !response.HandlerMustNotSend)
            {
                _logger.LogInformation("SlackMessageHandler: Decided to reply to message in {Channel}", messageEvent.Channel);
                // The reply is always composed text (SLK-004) and, being LLM output, renders as Markdown (LLM-014)
                var text = response.Text!;
                await _slackClient.SendMessageAsync(
                    messageEvent.Channel,
                    new SlackMessagePart
                    {
                        Text = text,
                        Segments = [new SlackMessageSegment { Kind = SlackMessageSegmentKind.Markdown, Content = text }]
                    });
            }
            else
            {
                _logger.LogInformation("SlackMessageHandler: Decided not to reply to message in {Channel}", messageEvent.Channel);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SlackMessageHandler: Error handling message {MessageId}", $"{messageEvent.Channel}-{messageEvent.Ts}");
        }
    }
}