namespace SlackCalendarBot.Application.Features.HandleSlackMessage;

public sealed record HandleSlackMessageRequest(
    string MessageId,
    string SenderId,
    bool IsBot,
    string ChannelId,
    bool IsPrivateMessage,
    bool IsMention,
    string? ThreadId,
    string? Text);
