using Microsoft.Extensions.Logging;

namespace SlackCalendarBot.Infrastructure.Configuration;

/// <summary>
/// Configuration for the log sink that persists the bot's own log entries.
/// </summary>
public sealed record LogSinkOptions
{
    public const string Section = "LogSink";

    /// <summary>
    /// The minimum level of the bot's own log lines that the sink persists (LOG-002).
    /// The default keeps the stored volume low: only warning and error lines.
    /// </summary>
    public LogLevel MinimumLevel { get; init; } = LogLevel.Warning;
}
