using SlackCalendarBot.Infrastructure.Slack;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Slack;

public sealed class MessageIdempotencyServiceTests
{
    [Fact]
    public void MarkAsProcessed_AddsMessage()
    {
        var service = new MessageIdempotencyService();
        var msgId = "m1";

        service.MarkAsProcessed(msgId);

        Assert.True(service.HasBeenProcessed(msgId));
    }

    [Fact]
    public void MarkAsProcessed_PreventsDuplicateDuplicates()
    {
        var service = new MessageIdempotencyService();
        var msgId = "m1";

        service.MarkAsProcessed(msgId);
        service.MarkAsProcessed(msgId);

        Assert.True(service.HasBeenProcessed(msgId));
    }

    [Fact]
    public void MarkAsProcessed_EvictsOldestWhenCapacityReached()
    {
        var service = new MessageIdempotencyService();

        for (int i = 0; i < 1000; i++)
        {
            service.MarkAsProcessed($"m{i}");
        }

        Assert.True(service.HasBeenProcessed("m0"));
        Assert.True(service.HasBeenProcessed("m999"));

        service.MarkAsProcessed("m1000");

        Assert.False(service.HasBeenProcessed("m0"));
        Assert.True(service.HasBeenProcessed("m1"));
        Assert.True(service.HasBeenProcessed("m1000"));
    }
}
