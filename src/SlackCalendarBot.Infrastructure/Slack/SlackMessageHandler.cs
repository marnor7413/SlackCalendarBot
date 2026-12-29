using SlackNet;
using SlackNet.Events;
using SlackCalendarBot.Application.Features.HandleSlackMessage;

namespace SlackCalendarBot.Infrastructure.Slack;

public sealed class SlackMessageHandler : IEventHandler<MessageEvent>
{
    private readonly HandleSlackMessageUseCase _useCase;
    private readonly SlackClient _slackClient;

    public SlackMessageHandler(HandleSlackMessageUseCase useCase, SlackClient slackClient)
    {
        _useCase = useCase;
        _slackClient = slackClient;
    }

    public async Task Handle(MessageEvent messageEvent)
    {
        // Ignore messages from bots or the bot itself (SLK-005)
        if (messageEvent.BotId != null)
        {
            return;
        }

        // Only process private messages (IMs) as mentions are handled by AppMention
        if (messageEvent.ChannelType != "im")
        {
            return;
        }

        var request = new HandleSlackMessageRequest(
            MessageId: $"{messageEvent.Channel}-{messageEvent.Ts}",
            SenderId: messageEvent.User,
            IsBot: false,
            ChannelId: messageEvent.Channel,
            IsPrivateMessage: true,
            IsMention: false,
            ThreadId: messageEvent.ThreadTs);

        var response = _useCase.Execute(request);

        if (response.ShouldReply)
        {
            await _slackClient.SendMessageAsync(
                messageEvent.Channel,
                response.Text!);
        }
    }
}
