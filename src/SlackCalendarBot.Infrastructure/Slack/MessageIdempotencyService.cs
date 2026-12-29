using SlackCalendarBot.Application.Abstractions;

namespace SlackCalendarBot.Infrastructure.Slack;

public sealed class MessageIdempotencyService : IMessageIdempotencyService
{
    private readonly HashSet<string> _processedMessages = new();
    private readonly Queue<string> _messageOrder = new();
    private readonly object _lock = new();
    private const int MaxCapacity = 1000;

    public bool HasBeenProcessed(string messageId)
    {
        lock (_lock)
        {
            return _processedMessages.Contains(messageId);
        }
    }

    public void MarkAsProcessed(string messageId)
    {
        lock (_lock)
        {
            if (_processedMessages.Add(messageId))
            {
                _messageOrder.Enqueue(messageId);

                if (_messageOrder.Count > MaxCapacity)
                {
                    var oldest = _messageOrder.Dequeue();
                    _processedMessages.Remove(oldest);
                }
            }
        }
    }
}
