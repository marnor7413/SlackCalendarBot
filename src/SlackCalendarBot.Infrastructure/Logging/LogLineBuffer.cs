using System.Threading.Channels;
using SlackCalendarBot.Infrastructure.Logging;

namespace SlackCalendarBot.Infrastructure.Logging;

/// <summary>
/// A bounded queue between the log sink and the persistence worker.
/// When the backlog is full the oldest lines make room for the newest so the
/// sink never blocks — a log failure must never stall the bot's reply path.
/// </summary>
public sealed class LogLineBuffer
{
    private const int Capacity = 1000;

    private readonly Channel<LogLine> _channel = Channel.CreateBounded<LogLine>(new BoundedChannelOptions(Capacity)
    {
        SingleReader = true,
        SingleWriter = false,
        FullMode = BoundedChannelFullMode.DropOldest
    });

    public ChannelReader<LogLine> Reader => _channel.Reader;

    public void TryAdd(LogLine line) => _channel.Writer.TryWrite(line);

    public void Complete() => _channel.Writer.Complete();
}
