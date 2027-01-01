using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Infrastructure.Slack;
using SlackNet;
using SlackNet.WebApi;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Slack;

public sealed class SlackClientTests
{
    private const string ChannelId = "C-1";
    private const string Text = "Hej";
    private const string ThreadTs = "1234.5678";
    private const string SentTs = "8765.4321";

    [Fact]
    public async Task SendMessageAsync_SendsMessageWithChannelAndThread()
    {
        var client = CreateClient(out var api);

        await client.SendMessageAsync(ChannelId, Text, ThreadTs, CancellationToken.None);

        await api.Chat.Received(1).PostMessage(
            Arg.Is<Message>(message => message.Channel == ChannelId && message.Text == Text && message.ThreadTs == ThreadTs),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendMessageAsync_SendsTopLevelMessageWithoutThread()
    {
        var client = CreateClient(out var api);

        await client.SendMessageAsync(ChannelId, Text, threadTs: null, CancellationToken.None);

        await api.Chat.Received(1).PostMessage(
            Arg.Is<Message>(message => message.Channel == ChannelId && message.Text == Text && message.ThreadTs == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendMessageAsync_ReturnsTsOfSentMessage_SLK009()
    {
        var client = CreateClient(out _);

        var ts = await client.SendMessageAsync(ChannelId, Text, ThreadTs, CancellationToken.None);

        Assert.Equal(SentTs, ts);
    }

    [Fact]
    public async Task SendMessageAsync_PassesCancellationTokenToApi()
    {
        var client = CreateClient(out var api);
        using var cancellation = new CancellationTokenSource();

        await client.SendMessageAsync(ChannelId, Text, ThreadTs, cancellation.Token);

        await api.Chat.Received(1).PostMessage(Arg.Any<Message>(), Arg.Is(cancellation.Token));
    }

    [Fact]
    public async Task SendMessageAsync_SlackAnswersError_ThrowsSlackSendFailed_ANN010()
    {
        var client = CreateClient(out var api);
        FailSend(api, new SlackException(new ErrorResponse { Error = "channel_not_found" }));

        var exception = await Assert.ThrowsAsync<SlackSendFailedException>(
            () => client.SendMessageAsync(ChannelId, Text, ThreadTs, CancellationToken.None));

        var slackError = Assert.IsType<SlackException>(exception!.InnerException);
        Assert.Equal("channel_not_found", slackError.ErrorCode);
    }

    [Fact]
    public async Task SendMessageAsync_Timeout_ThrowsUnwrapped_ANN010()
    {
        var client = CreateClient(out var api);
        FailSend(api, new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => client.SendMessageAsync(ChannelId, Text, ThreadTs, CancellationToken.None));
    }

    [Fact]
    public async Task SendMessageAsync_ConnectionLost_ThrowsUnwrapped_ANN010()
    {
        var client = CreateClient(out var api);
        FailSend(api, new HttpRequestException("The connection to Slack was lost."));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.SendMessageAsync(ChannelId, Text, ThreadTs, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateMessageAsync_UpdatesSentMessageWithChannelTsAndText()
    {
        var client = CreateClient(out var api);

        await client.UpdateMessageAsync(ChannelId, ThreadTs, Text, CancellationToken.None);

        await api.Chat.Received(1).Update(
            Arg.Is<MessageUpdate>(update => update.ChannelId == ChannelId && update.Ts == ThreadTs && update.Text == Text),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateMessageAsync_PassesCancellationTokenToApi()
    {
        var client = CreateClient(out var api);
        using var cancellation = new CancellationTokenSource();

        await client.UpdateMessageAsync(ChannelId, ThreadTs, Text, cancellation.Token);

        await api.Chat.Received(1).Update(Arg.Any<MessageUpdate>(), Arg.Is(cancellation.Token));
    }

    [Fact]
    public async Task UpdateMessageAsync_SlackAnswersError_ThrowsSlackUpdateFailed_ANN010()
    {
        var client = CreateClient(out var api);
        FailUpdate(api, new SlackException(new ErrorResponse { Error = "channel_not_found" }));

        var exception = await Assert.ThrowsAsync<SlackUpdateFailedException>(
            () => client.UpdateMessageAsync(ChannelId, ThreadTs, Text, CancellationToken.None));

        var slackError = Assert.IsType<SlackException>(exception!.InnerException);
        Assert.Equal("channel_not_found", slackError.ErrorCode);
    }

    [Fact]
    public async Task UpdateMessageAsync_Timeout_ThrowsUnwrapped_ANN010()
    {
        var client = CreateClient(out var api);
        FailUpdate(api, new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => client.UpdateMessageAsync(ChannelId, ThreadTs, Text, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateMessageAsync_ConnectionLost_ThrowsUnwrapped_ANN010()
    {
        var client = CreateClient(out var api);
        FailUpdate(api, new HttpRequestException("The connection to Slack was lost."));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.UpdateMessageAsync(ChannelId, ThreadTs, Text, CancellationToken.None));
    }

    private static SlackClient CreateClient(out ISlackApiClient api)
    {
        api = Substitute.For<ISlackApiClient>();
        api.Chat.PostMessage(Arg.Any<Message>(), Arg.Any<CancellationToken>())
            .Returns(new PostMessageResponse { Channel = ChannelId, Ts = SentTs });
        api.Chat.Update(Arg.Any<MessageUpdate>(), Arg.Any<CancellationToken>())
            .Returns(new MessageUpdateResponse { Channel = ChannelId, Ts = ThreadTs, Text = Text });
        return new SlackClient(api);
    }

    private static void FailSend(ISlackApiClient api, Exception exception)
        => api.Chat.PostMessage(Arg.Any<Message>(), Arg.Any<CancellationToken>()).ThrowsAsync(exception);

    private static void FailUpdate(ISlackApiClient api, Exception exception)
        => api.Chat.Update(Arg.Any<MessageUpdate>(), Arg.Any<CancellationToken>()).ThrowsAsync(exception);
}
