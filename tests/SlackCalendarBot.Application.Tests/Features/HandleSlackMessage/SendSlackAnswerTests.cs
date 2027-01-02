using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.Core;
using NSubstitute.ExceptionExtensions;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.HandleSlackMessage;
using SlackCalendarBot.Application.Messages;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.HandleSlackMessage;

public sealed class SendSlackAnswerTests
{
    private const string AppointedChannel = "general";
    private const string MessageId = "msg-1";
    private const string MemberQuestion = "Vilka händelser har vi närmaste 30 dagar?";

    private const string AnswerText = "Svar från Bert.";
    private const string ThreadNoteText = "Vill du skriva mer? Börja med @kalenderbert eller skriv till mig privat.";
    private const string SlowAnswerNoticeText = "Ett ögonblick, jag kollar...";
    private const string AnswerFailureNoticeText = "Något gick fel när jag skulle svara, så hela svaret kanske inte kom fram. Ställ gärna frågan igen.";
    private const string NoticeTs = "1735000000.123456";

    // 14:30 UTC is 15:30 in Europe/Stockholm, the same calendar day (2026-12-28).
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 28, 14, 30, 45, TimeSpan.Zero);

    [Fact]
    public async Task SendAnswer_PrivateMessage_AnswerOverSlackLimit_SendsExactlyTwoParts_Slk012()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: one over the per-message limit
        var fakes = Fakes.Create();
        var sentParts = new List<SlackMessagePart>();
        fakes.Slack
            .SendMessageAsync("D-private", Arg.Do<SlackMessagePart>(part => sentParts.Add(part)), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>())
            .Returns("ts-1");

        var response = await fakes.Sender.SendAnswerAsync(PrivateMessage(), Task.FromResult(longAnswer), CancellationToken.None);

        await fakes.Slack.Received(2).SendMessageAsync("D-private", Arg.Any<SlackMessagePart>(), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The answer is split into exactly two sendable parts, sent in order (SLK-012)
        Assert.Equal(longAnswer, string.Concat(sentParts.SelectMany(part => part.Segments).Select(segment => segment.Content))); // The parts together carry the whole answer, in order (SLK-012)
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_NoticeReplacedInThread_AnswerNotSentTwice_Slk003AndSlk004AndSlk009()
    {
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // Runs up to the notice send, then awaits the answer
        answer.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The notice stays in the question's thread (SLK-003)
        await fakes.Slack.Received(1).UpdateMessageAsync(AppointedChannel, NoticeTs, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}" && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), Arg.Any<CancellationToken>()); // The same message becomes the answer
        Assert.False(response.ShouldReply, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
        Assert.True(response.HandlerMustNotSend);
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_NoticeCannotBeSent_AnswerSentNormally_Slk009()
    {
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the notice send fails; the answer sends succeed

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // The notice send fails; the answer is sent as a new message
        answer.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The notice send is attempted and fails
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>()); // The member still gets the answer as a normal message, exactly once, in the thread with the thread note (SLK-003, SLK-010)
        await fakes.Slack.DidNotReceive().UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>()); // No notice reached Slack, so there is nothing to replace
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_PrivateMessage_NoticeCannotBeSent_AnswerSentWithoutThreadOrNote_Slk003AndSlk009()
    {
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the notice send fails; the answer sends succeed

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(PrivateMessage(), answer.Task, CancellationToken.None); // The notice send fails; the answer is sent as a new message
        answer.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The notice is attempted in the DM, without a thread
        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The member still gets the answer, exactly once, without a thread and without the thread note (SLK-003, SLK-010)
        await fakes.Slack.DidNotReceive().UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>()); // No notice reached Slack, so there is nothing to replace
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_NoticeAndAnswerSendFail_FailureNoticeSentOnceNoException_Slk014()
    {
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The notice send was dropped.")); // The slow-answer notice cannot be sent
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // The answer send as a new message fails too; the failure notice still goes out

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // The notice send fails; the answer is sent as a new message
        answer.TrySetResult(AnswerText);

        var response = await task; // A send failure must not escape to the handler

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The notice was attempted exactly once and never retried (SLK-004)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}" && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), "thread-1", Arg.Any<CancellationToken>()); // The answer was attempted exactly once and never resent (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the answer likely did not arrive, in the same thread (SLK-014)
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warning = Assert.Single(
            fakes.Logger.ReceivedCalls(),
            call => call.GetArguments()[3] is SlackSendFailedException);
        Assert.Contains(MessageId, LogMessage(warning)); // The answer failure is logged with the member's message id (LOG-001)
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_AllSendsFail_OnlyLoggedNoException_Slk014AndLog001()
    {
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The notice send was dropped.")); // The slow-answer notice cannot be sent
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException());
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // The failure notice itself cannot be sent either

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // Every send fails
        answer.TrySetResult(AnswerText);

        var response = await task; // No failure may escape to the handler

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The failure notice was attempted exactly once (SLK-014)
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warnings = fakes.Logger
            .ReceivedCalls()
            .Where(call => call.GetArguments()[0] is LogLevel level && level == LogLevel.Warning)
            .ToList();
        Assert.Equal(3, warnings.Count); // All three failures are recorded, not swallowed
        Assert.All(warnings, warning => Assert.Contains(MessageId, LogMessage(warning)));
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_UpdateFailsDefinitely_AnswerSentOnce_Slk004AndAnn010()
    {
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackUpdateFailedException());

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // The update failed, and Slack said so
        answer.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The notice that was sent
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}" && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), "thread-1", Arg.Any<CancellationToken>()); // The answer, exactly once (ANN-010)
        Assert.False(response.ShouldReply, "the answer has already been sent, so a second send would be a duplicate (SLK-004)");
        Assert.True(response.HandlerMustNotSend);
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_UpdateOutcomeUnknown_AnswerNotResent_Ann010()
    {
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The connection was dropped while updating the message."));

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // It is unknown whether the update was applied
        answer.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // Only the notice went out; resending could write the answer twice (ANN-010)
        Assert.False(response.ShouldReply);
        Assert.True(response.HandlerMustNotSend);
        fakes.Logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object?>(),
            Arg.Is<Exception?>(ex => ex is InvalidOperationException),
            Arg.Any<Func<object?, Exception?, string>>());
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_UpdateFailsDefinitely_AndFallbackSendFails_FailureNoticeSentOnce_Slk014()
    {
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // The fallback answer send fails; the notice and the failure notice still go out
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackUpdateFailedException());

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // The update failed, and Slack said so
        answer.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}" && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), "thread-1", Arg.Any<CancellationToken>()); // The answer was attempted exactly once, and never again (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the answer likely did not arrive, in the same thread (SLK-014)
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warning = Assert.Single(
            fakes.Logger.ReceivedCalls(),
            call => call.GetArguments()[3] is SlackSendFailedException);
        Assert.Contains(MessageId, LogMessage(warning)); // The failure is logged with the member's message id (LOG-001)
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_UpdateOutcomeUnknown_FailureNoticeSentOnceNoResend_Slk014AndAnn010()
    {
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The connection was dropped while updating the message."));

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // It is unknown whether the update was applied
        answer.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.DidNotReceive().SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // The answer is never sent again, even though the notice is still showing (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the answer may not have arrived (SLK-014)
        Assert.False(response.ShouldReply);
        Assert.True(response.HandlerMustNotSend);
        fakes.Logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object?>(),
            Arg.Is<Exception?>(ex => ex is InvalidOperationException),
            Arg.Any<Func<object?, Exception?, string>>());
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_ChannelAnswerExceedsLimit_FirstPartReplacesNotice_SecondSentInThreadWithNote_Slk009AndSlk010AndSlk012()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: one over the per-message limit
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // Runs up to the notice send, then awaits the answer
        answer.TrySetResult(longAnswer);

        var response = await task;

        await fakes.Slack.Received(1).UpdateMessageAsync(AppointedChannel, NoticeTs, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown && !part.Segments[0].Content.EndsWith(ThreadNoteText, StringComparison.Ordinal)), Arg.Any<CancellationToken>()); // The first part replaces the notice (SLK-009)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), "thread-1", Arg.Any<CancellationToken>()); // The second part follows in the notice's thread, the note last (SLK-010, SLK-012)
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_PrivateAnswerExceedsLimit_PartsNeverThreadedAndWithoutNote_Slk009AndSlk010AndSlk012()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: one over the per-message limit
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);

        var request = new HandleSlackMessageRequest(MessageId, "member-1", false, "D-private", true, false, "d-thread-1", MemberQuestion); // A private message that carries a thread
        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(request, answer.Task, CancellationToken.None); // Runs up to the notice send, then awaits the answer
        answer.TrySetResult(longAnswer);

        var response = await task;

        await fakes.Slack.Received(1).UpdateMessageAsync("D-private", NoticeTs, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown && !part.Segments[0].Content.EndsWith(ThreadNoteText, StringComparison.Ordinal)), Arg.Any<CancellationToken>()); // The first part replaces the notice (SLK-009); a private answer has no thread note (SLK-010)
        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The follow-up part is also delivered without a thread
        await fakes.Slack.DidNotReceive().SendMessageAsync("D-private", Arg.Any<SlackMessagePart>(), Arg.Is<string?>(threadId => threadId != null), Arg.Any<CancellationToken>()); // In a DM nothing is ever posted in a thread, even if the question had one (SLK-009)
        await fakes.Slack.DidNotReceive().SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // None of the parts carries the note either (SLK-010)
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_UpdateFailsDefinitely_LongAnswerSentOnceInOrder_Slk009AndSlk012AndAnn010()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: spans two parts
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackUpdateFailedException());

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // The update failed, and Slack said so
        answer.TrySetResult(longAnswer);

        var response = await task;

        var markdownSends = fakes.Slack.ReceivedCalls()
            .Where(call => call.GetArguments()[2] is "thread-1")
            .Select(call => (SlackMessagePart?)call.GetArguments()[1])
            .Where(part => part is not null && part!.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown)
            .Cast<SlackMessagePart>()
            .ToList();
        Assert.Equal(2, markdownSends.Count); // every part is sent exactly once (ANN-010, SLK-012)
        Assert.DoesNotContain(ThreadNoteText, markdownSends[0].Segments[0].Content); // the first part goes first, without the note
        Assert.EndsWith($"\n{ThreadNoteText}", markdownSends[1].Segments[0].Content); // the final part, with the note, follows (SLK-010)
        Assert.False(response.ShouldReply, "the answer has already been sent, so a second send would be a duplicate (SLK-004)");
        Assert.True(response.HandlerMustNotSend);
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_UpdateOutcomeUnknown_LongAnswerNotResent_Ann010()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: spans two parts
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The connection was dropped while updating the message."));

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // It is unknown whether the update was applied
        answer.TrySetResult(longAnswer);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // Only the notice went out
        await fakes.Slack.DidNotReceive().SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // Resending could write the answer twice (ANN-010)
        Assert.False(response.ShouldReply);
        Assert.True(response.HandlerMustNotSend);
        fakes.Logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object?>(),
            Arg.Is<Exception?>(ex => ex is InvalidOperationException),
            Arg.Any<Func<object?, Exception?, string>>());
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_SecondPartSendFails_FirstPartKeptNoResendOneWarning_Slk004AndSlk014()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: two parts
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the second part send fails (SLK-004)

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None); // Runs up to the notice send, then awaits the answer
        answer.TrySetResult(longAnswer);

        var response = await task; // A failed later part must not abort the handler

        await fakes.Slack.Received(1).UpdateMessageAsync(AppointedChannel, NoticeTs, Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>()); // The first part still replaces the notice (SLK-009)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), "thread-1", Arg.Any<CancellationToken>()); // The failed part is attempted exactly once and never resent (SLK-004)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the whole answer did not arrive (SLK-014)
        Assert.False(response.ShouldReply);
        Assert.True(response.HandlerMustNotSend, "the first part is already in Slack, so the handler must not send any part again (SLK-004)");

        var warning = Assert.Single(
            fakes.Logger.ReceivedCalls(),
            call => call.GetArguments()[0] is LogLevel level && level == LogLevel.Warning && LogMessage(call).Contains("a later part"));
        Assert.IsType<SlackSendFailedException>(warning.GetArguments()[3]); // The failure is named, not swallowed
        Assert.Contains(MessageId, LogMessage(warning)); // The warning names the member's message (SLK-004)
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_UpdateFailsDefinitely_SecondPartSendFails_OneWarningPerFailure_Slk004AndSlk014()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: two parts
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackUpdateFailedException()); // The update definitely did not happen (ANN-010)
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the second part send fails (SLK-004)

        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(ChannelMention(), answer.Task, CancellationToken.None);
        answer.TrySetResult(longAnswer);

        var response = await task; // Two failed sends must not abort the handler

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown && !part.Segments[0].Content.Contains(ThreadNoteText)), "thread-1", Arg.Any<CancellationToken>()); // The first part, sent as a new message, goes out exactly once (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), "thread-1", Arg.Any<CancellationToken>()); // The failed part is attempted exactly once and never resent (SLK-004)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the whole answer did not arrive (SLK-014)
        Assert.False(response.ShouldReply, "the first part is already in Slack, so the handler must not send any part again (SLK-004)");
        Assert.True(response.HandlerMustNotSend);

        var warning = Assert.Single(
            fakes.Logger.ReceivedCalls(),
            call => call.GetArguments()[0] is LogLevel level && level == LogLevel.Warning && LogMessage(call).Contains("a later part"));
        Assert.IsType<SlackSendFailedException>(warning.GetArguments()[3]); // The part failure is named, not swallowed
        Assert.Contains(MessageId, LogMessage(warning)); // The warning names the member's message (SLK-004)
        fakes.Logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object?>(),
            Arg.Is<Exception?>(ex => ex is SlackUpdateFailedException),
            Arg.Any<Func<object?, Exception?, string>>()); // The separate warning for the failed update (ANN-010)
    }

    [Fact]
    public async Task SendAnswer_SlowAnswer_PrivateMessage_NoticeNotInThreadAndTextWithoutNote_Slk009AndSlk010()
    {
        var fakes = Fakes.Create(expiredWindow: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);

        var request = new HandleSlackMessageRequest(MessageId, "member-1", false, "D-private", true, false, "d-thread-1", MemberQuestion);
        var answer = new TaskCompletionSource<string>();
        var task = fakes.Sender.SendAnswerAsync(request, answer.Task, CancellationToken.None); // A private message that carries a thread
        answer.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // In a DM the notice is never threaded, even if the question had a thread
        await fakes.Slack.DidNotReceive().SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "d-thread-1", Arg.Any<CancellationToken>());
        await fakes.Slack.Received(1).UpdateMessageAsync("D-private", NoticeTs, Arg.Is<SlackMessagePart>(p => p.Text == AnswerText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), Arg.Any<CancellationToken>()); // A private reply has no thread note (SLK-010)
        Assert.False(response.ShouldReply);
        Assert.True(response.HandlerMustNotSend);
    }

    [Fact]
    public async Task SendAnswer_FastAnswer_NoticeNotPostedOrUpdated_Slk009()
    {
        var fakes = Fakes.Create();

        var response = await fakes.Sender.SendAnswerAsync(PrivateMessage(), Task.FromResult(AnswerText), CancellationToken.None);

        Assert.True(response.ShouldReply);
        Assert.Equal(AnswerText, response.Text);
        await fakes.Slack.DidNotReceive().SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // The answer itself is sent, but never the slow-answer notice
        await fakes.Slack.DidNotReceive().UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>()); // A quick answer never leaves a notice behind
    }

    [Fact]
    public async Task SendAnswer_FastAnswer_SecondPartSendFails_NoResendOneWarning_Slk004AndSlk014()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: two parts
        var fakes = Fakes.Create();
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the second part send fails (SLK-004)

        var response = await fakes.Sender.SendAnswerAsync(ChannelMention(), Task.FromResult(longAnswer), CancellationToken.None); // The handler must not throw

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown && !part.Segments[0].Content.Contains(ThreadNoteText)), "thread-1", Arg.Any<CancellationToken>()); // The first part was sent in the thread (SLK-003, SLK-012)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), "thread-1", Arg.Any<CancellationToken>()); // The failed part is attempted exactly once and never resent (SLK-004)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the whole answer did not arrive (SLK-014)
        Assert.True(response.ShouldReply);
        Assert.True(response.ReplyInThread);
        Assert.True(response.HandlerMustNotSend, "the first part is already in Slack, so the handler must not send any part again (SLK-004)");

        var warning = Assert.Single(
            fakes.Logger.ReceivedCalls(),
            call => call.GetArguments()[0] is LogLevel level && level == LogLevel.Warning && LogMessage(call).Contains("a later part"));
        Assert.IsType<SlackSendFailedException>(warning.GetArguments()[3]); // The failure is named, not swallowed
        Assert.Contains(MessageId, LogMessage(warning)); // The warning names the member's message (SLK-004)
    }

    [Fact]
    public async Task SendAnswer_FastAnswer_FirstPartSendFailsDefinitely_FailureNoticeSentOnceNoException_Slk014()
    {
        var fakes = Fakes.Create();
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the answer send fails; the failure notice still goes out

        var response = await fakes.Sender.SendAnswerAsync(ChannelMention(), Task.FromResult(AnswerText), CancellationToken.None); // A send failure must not escape to the handler

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}" && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), "thread-1", Arg.Any<CancellationToken>()); // The answer was attempted exactly once (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the answer likely did not arrive, in the same thread (SLK-014)
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warning = Assert.Single(
            fakes.Logger.ReceivedCalls(),
            call => call.GetArguments()[3] is SlackSendFailedException);
        Assert.Contains(MessageId, LogMessage(warning)); // The failure is logged with the member's message id (LOG-001)
    }

    [Fact]
    public async Task SendAnswer_FastAnswer_FirstPartSendOutcomeUnknown_FailureNoticeSentOnceNoException_Slk014AndAnn010()
    {
        var fakes = Fakes.Create();
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The send dropped mid-flight.")); // It is unknown whether Slack kept the message

        var response = await fakes.Sender.SendAnswerAsync(ChannelMention(), Task.FromResult(AnswerText), CancellationToken.None); // A send failure must not escape to the handler

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}" && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), "thread-1", Arg.Any<CancellationToken>()); // The answer was attempted exactly once (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the answer may not have arrived (SLK-014)
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warning = Assert.Single(
            fakes.Logger.ReceivedCalls(),
            call => call.GetArguments()[3] is InvalidOperationException);
        Assert.Contains(MessageId, LogMessage(warning));
    }

    [Fact]
    public async Task SendAnswer_FastAnswer_FirstPartAndNoticeSendBothFail_OnlyLoggedNoException_Slk014AndLog001()
    {
        var fakes = Fakes.Create();
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // The failure notice itself cannot be sent either
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException());

        var response = await fakes.Sender.SendAnswerAsync(ChannelMention(), Task.FromResult(AnswerText), CancellationToken.None); // Neither failure may escape to the handler

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The notice was attempted exactly once
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warnings = fakes.Logger
            .ReceivedCalls()
            .Where(call => call.GetArguments()[0] is LogLevel level && level == LogLevel.Warning)
            .ToList();
        Assert.Equal(2, warnings.Count); // Both failures are recorded, not swallowed
        Assert.All(warnings, warning => Assert.Contains(MessageId, LogMessage(warning)));
    }

    [Fact]
    public async Task SendAnswer_FastAnswer_PrivateMessage_FirstPartSendFails_FailureNoticeSentInDmNotThreaded_Slk014AndSlk009()
    {
        var fakes = Fakes.Create();
        var request = new HandleSlackMessageRequest(MessageId, "member-1", false, "D-private", true, false, "d-thread-1", MemberQuestion);
        fakes.Slack
            .SendMessageAsync(request.ChannelId, Arg.Is<SlackMessagePart>(p => p.Text == AnswerText), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the answer send fails; the failure notice still goes out

        var response = await fakes.Sender.SendAnswerAsync(request, Task.FromResult(AnswerText), CancellationToken.None); // A send failure must not escape to the handler

        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // The answer was attempted exactly once (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The notice stays in the conversation, even though the question arrived in a thread (SLK-014, SLK-009)
        await fakes.Slack.DidNotReceive().SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText), "d-thread-1", Arg.Any<CancellationToken>());
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warning = Assert.Single(
            fakes.Logger.ReceivedCalls(),
            call => call.GetArguments()[3] is SlackSendFailedException);
        Assert.Contains(MessageId, LogMessage(warning)); // The failure is logged with the member's message id (LOG-001)
    }

    private static string LogMessage(ICall call)
    {
        if (call.GetArguments()[4] is not Delegate formatter)
        {
            throw new InvalidOperationException("The log call did not use the expected formatter overload.");
        }

        var rendered = formatter.DynamicInvoke(call.GetArguments()[2], call.GetArguments()[3]);
        if (rendered is not string message)
        {
            throw new InvalidOperationException("The log formatter did not render a message.");
        }

        return message;
    }

    private static HandleSlackMessageRequest ChannelMention(string? text = MemberQuestion, bool isMention = true)
    {
        return new(MessageId, "member-1", false, AppointedChannel, false, isMention, "thread-1", text);
    }

    private static HandleSlackMessageRequest PrivateMessage(string? text = MemberQuestion)
    {
        return new(MessageId, "member-1", false, "D-private", true, false, null, text);
    }

    private sealed class Fakes
    {
        private Fakes(ISlackClient slack, ILogger<SendSlackAnswer> logger, SendSlackAnswer sender)
        {
            Slack = slack;
            Logger = logger;
            Sender = sender;
        }

        public ISlackClient Slack { get; }

        public ILogger<SendSlackAnswer> Logger { get; }

        public SendSlackAnswer Sender { get; }

        public static Fakes Create(bool expiredWindow = false)
        {
            var slack = Substitute.For<ISlackClient>();
            var logger = Substitute.For<ILogger<SendSlackAnswer>>();
            TimeProvider timeProvider = expiredWindow ? new ExpiredWindowTimeProvider() : TimeProvider.System;
            var sender = new SendSlackAnswer(slack, timeProvider, logger);
            return new Fakes(slack, logger, sender);
        }
    }

    /// <summary>
    /// Test-only clock for the slow-answer path (SLK-009): a timer expires the moment it is created,
    /// so the window has already passed when the answer is awaited. No test waits for a real second.
    /// </summary>
    private sealed class ExpiredWindowTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return FixedNow;
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            callback(state);
            return new AlreadyFiredTimer();
        }

        private sealed class AlreadyFiredTimer : ITimer
        {
            public bool Change(TimeSpan dueTimeTimeout, TimeSpan period)
            {
                return true;
            }

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync()
            {
                return default;
            }
        }
    }
}
