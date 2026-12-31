using NSubstitute;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.HandleSlackMessage;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.HandleSlackMessage;

public sealed class HandleSlackMessageTests
{
    private readonly IMessageIdempotencyService _idempotencyService = Substitute.For<IMessageIdempotencyService>();
    private readonly ISlackConfiguration _slackConfig = Substitute.For<ISlackConfiguration>();
    private readonly Microsoft.Extensions.Logging.ILogger<HandleSlackMessageUseCase> _logger = Substitute.For<Microsoft.Extensions.Logging.ILogger<HandleSlackMessageUseCase>>();
    private readonly HandleSlackMessageUseCase _handler;

    public HandleSlackMessageTests()
    {
        _slackConfig.AppointedChannelId.Returns("C-APPOINTED");
        _handler = new HandleSlackMessageUseCase(_idempotencyService, _slackConfig, _logger);
    }

    [Fact]
    public void Execute_WhenMessageIsFromBot_ReturnsNoReply_SLK_005()
    {
        var request = new HandleSlackMessageRequest("m1", "u1", true, "C-APPOINTED", false, true, null, null);

        var result = _handler.Execute(request);

        Assert.False(result.ShouldReply);
    }

    [Fact]
    public void Execute_WhenMessageIsDuplicate_ReturnsNoReply_SLK_004()
    {
        var request = new HandleSlackMessageRequest("m1", "u1", false, "C-APPOINTED", false, true, null, null);
        _idempotencyService.HasBeenProcessed("m1").Returns(true);

        var result = _handler.Execute(request);

        Assert.False(result.ShouldReply);
    }

    [Fact]
    public void Execute_WhenMessageIsInOtherChannel_ReturnsNoReply_SLK_001()
    {
        var request = new HandleSlackMessageRequest("m1", "u1", false, "C-OTHER", false, true, null, null);

        var result = _handler.Execute(request);

        Assert.False(result.ShouldReply);
    }

    [Fact]
    public void Execute_WhenMentionInAppointedChannel_ReturnsReplyInThreadWithNote_SLK_001_SLK_002_SLK_003_SLK_010()
    {
        var request = new HandleSlackMessageRequest("m1", "u1", false, "C-APPOINTED", false, true, null, null);

        var result = _handler.Execute(request);

        Assert.True(result.ShouldReply);
        Assert.True(result.ReplyInThread);
        Assert.Contains("Hej! Jag är inte riktigt klar än", result.Text!);
        Assert.Contains("Vill du skriva mer?", result.Text!);
        _idempotencyService.Received(1).MarkAsProcessed("m1");
    }

    [Fact]
    public void Execute_WhenMessageInAppointedChannelIsNotMention_ReturnsNoReply_SLK_002()
    {
        var request = new HandleSlackMessageRequest("m1", "u1", false, "C-APPOINTED", false, false, null, null);

        var result = _handler.Execute(request);

        Assert.False(result.ShouldReply);
    }

    [Fact]
    public void Execute_WhenPrivateMessage_ReturnsReplyNotInThread_SLK_001()
    {
        var request = new HandleSlackMessageRequest("m1", "u1", false, "D-PRIVATE", true, false, null, null);

        var result = _handler.Execute(request);

        Assert.True(result.ShouldReply);
        Assert.False(result.ReplyInThread);
        Assert.Contains("Hej! Jag är inte riktigt klar än", result.Text!);
        Assert.DoesNotContain("Vill du skriva mer?", result.Text!);
        _idempotencyService.Received(1).MarkAsProcessed("m1");
    }
}
