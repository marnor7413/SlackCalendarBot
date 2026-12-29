using SlackNet;
using SlackNet.WebApi;

namespace SlackCalendarBot.Infrastructure.Slack;

public sealed class SlackClient
{
    private readonly ISlackApiClient _apiClient;

    public SlackClient(ISlackApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    public async Task SendMessageAsync(string channelId, string text, string? threadTs = null)
    {
        await _apiClient.Chat.PostMessage(new Message
        {
            Channel = channelId,
            Text = text,
            ThreadTs = threadTs
        });
    }
}
