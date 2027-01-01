using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Messages;
using SlackCalendarBot.Infrastructure.Slack;
using SlackNet;
using SlackNet.Blocks;
using SlackNet.WebApi;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Slack;

public sealed class SlackClientTests
{
    private const string ChannelId = "C-1";
    private const string Content = "Hej";
    private const string ThreadTs = "1234.5678";
    private const string SentTs = "8765.4321";

    [Fact]
    public async Task SendMessageAsync_MarkdownPart_PostsMarkdownBlockAndText_SLK012()
    {
        var client = CreateClient(out var api);

        var part = Part(SlackMessageSegmentKind.Markdown, Content);

        await client.SendMessageAsync(ChannelId, part, ThreadTs, CancellationToken.None);

        await api.Chat.Received(1).PostMessage(
            Arg.Is<Message>(message =>
                message.Channel == ChannelId &&
                message.Text == part.Text &&
                message.ThreadTs == ThreadTs &&
                message.Blocks != null &&
                message.Blocks.Count == 1 &&
                message.Blocks[0] is MarkdownBlock &&
                ((MarkdownBlock)message.Blocks[0]).Text == Content),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendMessageAsync_PlainTextPart_PostsSectionBlockWithPlainText_SLK013()
    {
        var client = CreateClient(out var api);

        var part = Part(SlackMessageSegmentKind.PlainText, Content);

        await client.SendMessageAsync(ChannelId, part, ThreadTs, CancellationToken.None);

        await api.Chat.Received(1).PostMessage(
            Arg.Is<Message>(message =>
                message.Channel == ChannelId &&
                message.Text == part.Text &&
                message.Blocks != null &&
                message.Blocks.Count == 1 &&
                message.Blocks[0] is SectionBlock &&
                IsPlainTextSection(message.Blocks[0], Content)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendMessageAsync_MultipleSegments_PostsBlocksInOrder_SLK012()
    {
        var client = CreateClient(out var api);

        var part = new SlackMessagePart
        {
            Text = "A long answer",
            Segments =
            [
                new SlackMessageSegment { Kind = SlackMessageSegmentKind.Markdown, Content = "Part **one**" },
                new SlackMessageSegment { Kind = SlackMessageSegmentKind.PlainText, Content = "12:00" },
                new SlackMessageSegment { Kind = SlackMessageSegmentKind.Markdown, Content = "Part two" }
            ]
        };

        await client.SendMessageAsync(ChannelId, part, ThreadTs, CancellationToken.None);

        await api.Chat.Received(1).PostMessage(
            Arg.Is<Message>(message =>
                message.Text == part.Text &&
                message.Blocks != null &&
                message.Blocks.Count == 3 &&
                message.Blocks[0] is MarkdownBlock &&
                ((MarkdownBlock)message.Blocks[0]).Text == "Part **one**" &&
                message.Blocks[1] is SectionBlock &&
                IsPlainTextSection(message.Blocks[1], "12:00") &&
                message.Blocks[2] is MarkdownBlock &&
                ((MarkdownBlock)message.Blocks[2]).Text == "Part two"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendMessageAsync_SendsTopLevelMessageWithoutThread()
    {
        var client = CreateClient(out var api);

        var part = Part(SlackMessageSegmentKind.Markdown, Content);

        await client.SendMessageAsync(ChannelId, part, threadTs: null, CancellationToken.None);

        await api.Chat.Received(1).PostMessage(
            Arg.Is<Message>(message => message.Channel == ChannelId && message.ThreadTs == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendMessageAsync_ReturnsTsOfSentMessage_SLK009()
    {
        var client = CreateClient(out _);

        var ts = await client.SendMessageAsync(ChannelId, Part(SlackMessageSegmentKind.Markdown, Content), ThreadTs, CancellationToken.None);

        Assert.Equal(SentTs, ts);
    }

    [Fact]
    public async Task SendMessageAsync_PassesCancellationTokenToApi()
    {
        var client = CreateClient(out var api);
        using var cancellation = new CancellationTokenSource();

        await client.SendMessageAsync(ChannelId, Part(SlackMessageSegmentKind.Markdown, Content), ThreadTs, cancellation.Token);

        await api.Chat.Received(1).PostMessage(Arg.Any<Message>(), Arg.Is(cancellation.Token));
    }

    [Fact]
    public async Task SendMessageAsync_SlackAnswersError_ThrowsSlackSendFailed_ANN010()
    {
        var client = CreateClient(out var api);
        FailSend(api, new SlackException(new ErrorResponse { Error = "channel_not_found" }));

        var exception = await Assert.ThrowsAsync<SlackSendFailedException>(
            () => client.SendMessageAsync(ChannelId, Part(SlackMessageSegmentKind.Markdown, Content), ThreadTs, CancellationToken.None));

        var slackError = Assert.IsType<SlackException>(exception!.InnerException);
        Assert.Equal("channel_not_found", slackError.ErrorCode);
    }

    [Fact]
    public async Task SendMessageAsync_Timeout_ThrowsUnwrapped_ANN010()
    {
        var client = CreateClient(out var api);
        FailSend(api, new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => client.SendMessageAsync(ChannelId, Part(SlackMessageSegmentKind.Markdown, Content), ThreadTs, CancellationToken.None));
    }

    [Fact]
    public async Task SendMessageAsync_ConnectionLost_ThrowsUnwrapped_ANN010()
    {
        var client = CreateClient(out var api);
        FailSend(api, new HttpRequestException("The connection to Slack was lost."));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.SendMessageAsync(ChannelId, Part(SlackMessageSegmentKind.Markdown, Content), ThreadTs, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateMessageAsync_MarkdownPart_UpdatesWithBlocksAndText_SLK012()
    {
        var client = CreateClient(out var api);

        var part = Part(SlackMessageSegmentKind.Markdown, Content);

        await client.UpdateMessageAsync(ChannelId, ThreadTs, part, CancellationToken.None);

        await api.Chat.Received(1).Update(
            Arg.Is<MessageUpdate>(update =>
                update.ChannelId == ChannelId &&
                update.Ts == ThreadTs &&
                update.Text == part.Text &&
                update.Blocks != null &&
                update.Blocks.Count == 1 &&
                update.Blocks[0] is MarkdownBlock &&
                ((MarkdownBlock)update.Blocks[0]).Text == Content),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateMessageAsync_PlainTextPart_UpdatesWithSectionBlock_SLK013()
    {
        var client = CreateClient(out var api);

        var part = Part(SlackMessageSegmentKind.PlainText, Content);

        await client.UpdateMessageAsync(ChannelId, ThreadTs, part, CancellationToken.None);

        await api.Chat.Received(1).Update(
            Arg.Is<MessageUpdate>(update =>
                update.ChannelId == ChannelId &&
                update.Ts == ThreadTs &&
                update.Text == part.Text &&
                update.Blocks != null &&
                update.Blocks.Count == 1 &&
                update.Blocks[0] is SectionBlock &&
                IsPlainTextSection(update.Blocks[0], Content)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateMessageAsync_PassesCancellationTokenToApi()
    {
        var client = CreateClient(out var api);
        using var cancellation = new CancellationTokenSource();

        await client.UpdateMessageAsync(ChannelId, ThreadTs, Part(SlackMessageSegmentKind.Markdown, Content), cancellation.Token);

        await api.Chat.Received(1).Update(Arg.Any<MessageUpdate>(), Arg.Is(cancellation.Token));
    }

    [Fact]
    public async Task UpdateMessageAsync_SlackAnswersError_ThrowsSlackUpdateFailed_ANN010()
    {
        var client = CreateClient(out var api);
        FailUpdate(api, new SlackException(new ErrorResponse { Error = "channel_not_found" }));

        var exception = await Assert.ThrowsAsync<SlackUpdateFailedException>(
            () => client.UpdateMessageAsync(ChannelId, ThreadTs, Part(SlackMessageSegmentKind.Markdown, Content), CancellationToken.None));

        var slackError = Assert.IsType<SlackException>(exception!.InnerException);
        Assert.Equal("channel_not_found", slackError.ErrorCode);
    }

    [Fact]
    public async Task UpdateMessageAsync_Timeout_ThrowsUnwrapped_ANN010()
    {
        var client = CreateClient(out var api);
        FailUpdate(api, new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => client.UpdateMessageAsync(ChannelId, ThreadTs, Part(SlackMessageSegmentKind.Markdown, Content), CancellationToken.None));
    }

    [Fact]
    public async Task UpdateMessageAsync_ConnectionLost_ThrowsUnwrapped_ANN010()
    {
        var client = CreateClient(out var api);
        FailUpdate(api, new HttpRequestException("The connection to Slack was lost."));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.UpdateMessageAsync(ChannelId, ThreadTs, Part(SlackMessageSegmentKind.Markdown, Content), CancellationToken.None));
    }

    private static bool IsPlainTextSection(Block? block, string expectedText)
        => (block as SectionBlock)?.Text is PlainText { Type: "plain_text" } text && text.Text == expectedText;

    private static SlackMessagePart Part(SlackMessageSegmentKind kind, string content) => new()
    {
        Text = content,
        Segments = [new SlackMessageSegment { Kind = kind, Content = content }]
    };

    private static SlackClient CreateClient(out ISlackApiClient api)
    {
        api = Substitute.For<ISlackApiClient>();
        api.Chat.PostMessage(Arg.Any<Message>(), Arg.Any<CancellationToken>())
            .Returns(new PostMessageResponse { Channel = ChannelId, Ts = SentTs });
        api.Chat.Update(Arg.Any<MessageUpdate>(), Arg.Any<CancellationToken>())
            .Returns(new MessageUpdateResponse { Channel = ChannelId, Ts = ThreadTs, Text = Content });
        return new SlackClient(api);
    }

    private static void FailSend(ISlackApiClient api, Exception exception)
        => api.Chat.PostMessage(Arg.Any<Message>(), Arg.Any<CancellationToken>()).ThrowsAsync(exception);

    private static void FailUpdate(ISlackApiClient api, Exception exception)
        => api.Chat.Update(Arg.Any<MessageUpdate>(), Arg.Any<CancellationToken>()).ThrowsAsync(exception);
}
