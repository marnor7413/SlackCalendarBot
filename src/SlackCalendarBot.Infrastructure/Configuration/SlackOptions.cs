namespace SlackCalendarBot.Infrastructure.Configuration;

public sealed record SlackOptions
{
    public const string Section = "Slack";

    public required string BotToken { get; init; }
    public required string AppToken { get; init; }
    public required string ChannelId { get; init; }
}
