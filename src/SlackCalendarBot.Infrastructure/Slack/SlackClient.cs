using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Messages;
using SlackNet;
using SlackNet.Blocks;
using SlackNet.WebApi;

namespace SlackCalendarBot.Infrastructure.Slack;

public sealed class SlackClient : ISlackClient
{
    private readonly ISlackApiClient _apiClient;

    public SlackClient(ISlackApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    public async Task<string> SendMessageAsync(string channelId, SlackMessagePart part, string? threadTs = null, CancellationToken cancellationToken = default)
    {
        try
        {
            // SLK-009 needs the sent message's ts to replace the notice with the real answer.
            var response = await _apiClient.Chat.PostMessage(new Message
            {
                Channel = channelId,
                Blocks = ToBlocks(part),
                // The visible content lives in the blocks; Text is Slack's fallback (mobile
                // notifications) and must always be set (SLK-012)
                Text = part.Text,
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

    public async Task UpdateMessageAsync(string channelId, string ts, SlackMessagePart part, CancellationToken cancellationToken = default)
    {
        try
        {
            // The replaced message carries the same blocks and text a direct send would (SLK-012),
            // so the notice is never left standing with different content (SLK-009)
            await _apiClient.Chat.Update(new MessageUpdate
            {
                ChannelId = channelId,
                Ts = ts,
                Blocks = ToBlocks(part),
                Text = part.Text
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

    private static IList<Block> ToBlocks(SlackMessagePart part)
    {
        var blocks = new List<Block>(part.Segments.Count);

        foreach (var segment in part.Segments)
        {
            // PlainText stays plain: calendar data must not render as links or mentions (SLK-013)
            blocks.Add(segment.Kind switch
            {
                SlackMessageSegmentKind.Markdown => new MarkdownBlock { Text = segment.Content },
                SlackMessageSegmentKind.PlainText => new SectionBlock { Text = new PlainText(segment.Content) },
                var unknown => throw new ArgumentOutOfRangeException(nameof(part), unknown, "Unsupported message segment kind")
            });
        }

        return blocks;
    }
}
