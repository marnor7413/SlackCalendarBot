namespace SlackCalendarBot.Infrastructure.Configuration;

public sealed record LlmOptions
{
    public const string Section = "Llm";

    public required string Endpoint { get; init; }
    public required string Model { get; init; }
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
    public int MaxCharacters { get; init; } = 300;
}
