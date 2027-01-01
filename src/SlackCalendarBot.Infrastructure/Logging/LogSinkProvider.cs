using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace SlackCalendarBot.Infrastructure.Logging;

/// <summary>
/// A sink that accepts the bot's own log categories (LOG-001) and hands them to the
/// <see cref="LogLineBuffer"/>. Enqueueing never blocks the caller, so a failing database
/// can never stall Slack's reply path. The owner's minimum level (LOG-004) is applied by
/// the worker at write time, because it is the only part that can read the database.
/// </summary>
public sealed class LogSinkProvider : ILoggerProvider
{
    private readonly TimeProvider _timeProvider;
    private readonly LogLineBuffer _buffer;

    public LogSinkProvider(TimeProvider timeProvider, LogLineBuffer buffer)
    {
        _timeProvider = timeProvider;
        _buffer = buffer;
    }

    public ILogger CreateLogger(string categoryName)
    {
        // LOG-001: never store logs from another component (SlackNet, the framework...).
        // LOG-003: never store the sink's own diagnostics either, or they re-enter the same
        // buffer and a dropped-line diagnostic re-triggers itself forever.
        if (!LogLineFilter.IsOwnedCategory(categoryName) || LogLineFilter.IsSinkCategory(categoryName))
        {
            return NullLogger.Instance;
        }

        return new SinkLogger(categoryName, _timeProvider, _buffer);
    }

    public void Dispose()
    {
    }

    private sealed class SinkLogger : ILogger
    {
        private readonly string _categoryName;
        private readonly TimeProvider _timeProvider;
        private readonly LogLineBuffer _buffer;

        public SinkLogger(string categoryName, TimeProvider timeProvider, LogLineBuffer buffer)
        {
            _categoryName = categoryName;
            _timeProvider = timeProvider;
            _buffer = buffer;
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => NullScope.Instance;

        public IDisposable? BeginScope<TState>(TState state, Func<TState, string>? formatState)
            => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel)
            => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string>? formatter)
        {
            // LOG-001 and LOG-003 are enforced in CreateLogger: a SinkLogger is only created for
            // owned categories that are not the sink itself.
            var message = formatter is not null
                ? formatter(state, exception)
                : state?.ToString() ?? string.Empty;

            _buffer.TryAdd(new LogLine(
                _timeProvider.GetUtcNow(),
                logLevel,
                _categoryName,
                message,
                exception?.ToString()));
        }

        private sealed class NullScope : IDisposable
        {
            public static NullScope Instance { get; } = new();

            public void Dispose()
            {
            }
        }
    }
}
