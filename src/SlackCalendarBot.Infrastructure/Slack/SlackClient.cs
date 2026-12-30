using SlackCalendarBot.Application.Abstractions;
using SlackNet;
using SlackNet.WebApi;

namespace SlackCalendarBot.Infrastructure.Slack;

public sealed class SlackClient : ISlackClient
{
    private readonly ISlackApiClient _apiClient;

    public SlackClient(ISlackApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    public async Task SendMessageAsync(string channelId, string text, string? threadTs = null, CancellationToken cancellationToken = default)
    {
        await _apiClient.Chat.PostMessage(new Message
        {
            Channel = channelId,
            Text = text,
            ThreadTs = threadTs
        }, cancellationToken);
    }
}
