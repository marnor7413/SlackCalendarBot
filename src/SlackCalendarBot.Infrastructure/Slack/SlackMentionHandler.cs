using SlackNet;
using SlackNet.Events;
using SlackCalendarBot.Application.Features.HandleSlackMessage;

namespace SlackCalendarBot.Infrastructure.Slack;

public sealed class SlackMentionHandler : IEventHandler<AppMention>
{
    private readonly HandleSlackMessageUseCase _useCase;
    private readonly SlackClient _slackClient;

    public SlackMentionHandler(HandleSlackMessageUseCase useCase, SlackClient slackClient)
    {
        _useCase = useCase;
        _slackClient = slackClient;
    }

    public async Task Handle(AppMention appMention)
    {
        var request = new HandleSlackMessageRequest(
            MessageId: $"{appMention.Channel}-{appMention.Ts}",
            SenderId: appMention.User,
            IsBot: false, // AppMention is typically from users
            ChannelId: appMention.Channel,
            IsPrivateMessage: false,
            IsMention: true,
            ThreadId: appMention.ThreadTs);

        var response = _useCase.Execute(request);

        if (response.ShouldReply)
        {
            await _slackClient.SendMessageAsync(
                appMention.Channel,
                response.Text!,
                response.ReplyInThread ? (appMention.ThreadTs ?? appMention.Ts) : null);
        }
    }
}
