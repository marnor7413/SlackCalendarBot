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

    private static SlackClient CreateClient(out ISlackApiClient api)
    {
        api = Substitute.For<ISlackApiClient>();
        api.Chat.PostMessage(Arg.Any<Message>(), Arg.Any<CancellationToken>())
            .Returns(new PostMessageResponse { Channel = ChannelId });
        return new SlackClient(api);
    }

    private static void FailSend(ISlackApiClient api, Exception exception)
        => api.Chat.PostMessage(Arg.Any<Message>(), Arg.Any<CancellationToken>()).ThrowsAsync(exception);
}
