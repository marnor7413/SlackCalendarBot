using System;
using Microsoft.Extensions.Logging;

namespace SlackCalendarBot.Infrastructure.Logging;

/// <summary>
/// Decides whether a log line may be stored.
/// LOG-001: only the bot's own log categories enter the stored log.
/// LOG-004: the threshold is the owner-configured minimum level (LogSink section).
/// LOG-003: the sink's own diagnostics stay console-only, so a "Dropped N log line(s)"
/// line never re-enters the buffer the sink is about to drain.
/// </summary>
public static class LogLineFilter
{
    private const string SinkCategoryPrefix = "SlackCalendarBot.Infrastructure.Logging.";

    public static bool IsOwnedCategory(string category)
        => category.StartsWith("SlackCalendarBot.", StringComparison.Ordinal);

    /// <summary>LOG-003: the log sink's own categories (worker, provider, buffer).</summary>
    public static bool IsSinkCategory(string category)
        => category.StartsWith(SinkCategoryPrefix, StringComparison.Ordinal);

    public static bool ShouldStore(string category, LogLevel level, LogLevel threshold)
        => IsOwnedCategory(category) && !IsSinkCategory(category) && level >= threshold;
}
