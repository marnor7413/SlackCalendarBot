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

    public async Task<string> SendMessageAsync(string channelId, string text, string? threadTs = null, CancellationToken cancellationToken = default)
    {
        try
        {
            // SLK-009 needs the sent message's ts to replace the notice with the real answer.
            var response = await _apiClient.Chat.PostMessage(new Message
            {
                Channel = channelId,
                Text = text,
                ThreadTs = threadTs
            }, cancellationToken);
            return response.Ts;
        }
        // SlackNet throws SlackException only when Slack answered ok=false: the message
        // definitely did not reach the channel, so it is safe to resend (ANN-010).
        // Any other failure leaves the outcome unknown and must not be wrapped.
        catch (SlackNet.SlackException slackError)
        {
            throw new SlackSendFailedException(slackError);
        }
    }

    public async Task UpdateMessageAsync(string channelId, string ts, string text, CancellationToken cancellationToken = default)
    {
        try
        {
            await _apiClient.Chat.Update(new MessageUpdate
            {
                ChannelId = channelId,
                Ts = ts,
                Text = text
            }, cancellationToken);
        }
        // SlackNet throws SlackException only when Slack answered ok=false: the update
        // definitely did not take effect, so it is safe to try again (ANN-010).
        // Any other failure leaves the outcome unknown and must not be wrapped.
        catch (SlackNet.SlackException slackError)
        {
            throw new SlackUpdateFailedException(slackError);
        }
    }
}
