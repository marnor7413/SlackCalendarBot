using System;
using Microsoft.Extensions.Logging;

namespace SlackCalendarBot.Infrastructure.Logging;

/// <summary>A log line waiting to be persisted by the persistence worker.</summary>
/// <param name="RecordedAtUtc">When the line was logged. Fixed at enqueue time, not write time.</param>
/// <param name="Level">The level the line was logged at.</param>
/// <param name="Category">The logging category, e.g. "SlackCalendarBot.Application.Features.HandleSlackMessage.HandleSlackMessage".</param>
/// <param name="Message">What happened.</param>
/// <param name="Details">The exception text when the logged failure had one, otherwise null.</param>
public readonly record struct LogLine(
    DateTimeOffset RecordedAtUtc,
    LogLevel Level,
    string Category,
    string Message,
    string? Details);
