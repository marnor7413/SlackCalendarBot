namespace SlackCalendarBot.Domain.Logging;

/// <summary>
/// A log line stored in the database (LOG-001): when it happened, what happened,
/// and when it failed, why. Never member message text, never secrets.
/// </summary>
public class LogEntry
{
    public Guid Id { get; set; }

    /// <summary>The level's <see cref="Microsoft.Extensions.Logging.LogLevel"/> value as an int, keeping the column framework-agnostic.</summary>
    public int Level { get; set; }

    public string Category { get; set; } = null!;

    public string Message { get; set; } = null!;

    /// <summary>The failure reason: the exception text when the logged failure had one.</summary>
    public string? Details { get; set; }

    public DateTimeOffset RecordedAtUtc { get; set; }
}
