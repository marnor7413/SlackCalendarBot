namespace SlackCalendarBot.Application.Abstractions;

public interface IMessageIdempotencyService
{
    bool HasBeenProcessed(string messageId);
    void MarkAsProcessed(string messageId);
}
