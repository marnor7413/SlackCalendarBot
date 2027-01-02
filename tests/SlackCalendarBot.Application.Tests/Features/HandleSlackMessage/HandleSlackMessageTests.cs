using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.Core;
using NSubstitute.ExceptionExtensions;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.ComposeConversationAnswer;
using SlackCalendarBot.Application.Features.HandleSlackMessage;
using SlackCalendarBot.Application.Messages;
using SlackCalendarBot.Domain.Events;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.HandleSlackMessage;

public sealed class HandleSlackMessageTests
{
    private const string AppointedChannel = "general";
    private const string MessageId = "msg-1";
    private const string MemberQuestion = "Vilka händelser har vi närmaste 30 dagar?";

    private const string CalendarId = "primary";
    private const string TimeZone = "Europe/Stockholm";
    private const int DaysAhead = 30;

    // 14:30 UTC is 15:30 in Europe/Stockholm, the same calendar day (2026-12-28).
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 28, 14, 30, 45, TimeSpan.Zero);

    private const string AnswerText = "Svar från Bert.";
    private const string ThreadNoteText = "Vill du skriva mer? Börja med @kalenderbert eller skriv till mig privat.";
    private const string CalendarUnavailableText = "Jag är ledsen, jag kan inte läsa kalendern just nu. Försök gärna igen om en liten stund.";
    private const string SlowAnswerNoticeText = "Ett ögonblick, jag kollar...";
    private const string AnswerFailureNoticeText = "Något gick fel när jag skulle svara, så hela svaret kanske inte kom fram. Ställ gärna frågan igen.";
    private const string NoticeTs = "1735000000.123456";

    [Fact]
    public async Task Execute_BotMessage_IgnoresWithoutReply_Slk005()
    {
        var fakes = Fakes.Create();

        var response = await fakes.UseCase.ExecuteAsync(BotMessage(), CancellationToken.None);

        Assert.False(response.ShouldReply);
        Assert.Null(response.Text);
        Assert.False(response.ReplyInThread);
        fakes.Idempotency.DidNotReceive().HasBeenProcessed(MessageId);
        fakes.Idempotency.DidNotReceive().MarkAsProcessed(MessageId);
        ComposerWasNotCalled(fakes);
        CalendarWasNotCalled(fakes);
    }

    [Fact]
    public async Task Execute_AlreadyProcessedMessage_IgnoresWithoutReply_Slk004()
    {
        var fakes = Fakes.Create(alreadyProcessed: true);

        var response = await fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None);

        Assert.False(response.ShouldReply);
        fakes.Idempotency.Received(1).HasBeenProcessed(MessageId);
        fakes.Idempotency.DidNotReceive().MarkAsProcessed(MessageId);
        ComposerWasNotCalled(fakes);
        CalendarWasNotCalled(fakes);
    }

    [Fact]
    public async Task Execute_MessageInAnotherChannel_IgnoresWithoutReply_Slk001()
    {
        var fakes = Fakes.Create();
        var request = new HandleSlackMessageRequest(MessageId, "member-1", false, "other-channel", false, true, "thread-1", MemberQuestion);

        var response = await fakes.UseCase.ExecuteAsync(request, CancellationToken.None);

        Assert.False(response.ShouldReply);
        fakes.Idempotency.DidNotReceive().MarkAsProcessed(MessageId);
        ComposerWasNotCalled(fakes);
        CalendarWasNotCalled(fakes);
    }

    [Fact]
    public async Task Execute_ChannelMessageWithoutMention_IgnoresWithoutReply_Slk002()
    {
        var fakes = Fakes.Create();

        var response = await fakes.UseCase.ExecuteAsync(ChannelMention(isMention: false), CancellationToken.None);

        Assert.False(response.ShouldReply);
        fakes.Idempotency.DidNotReceive().MarkAsProcessed(MessageId);
        ComposerWasNotCalled(fakes);
        CalendarWasNotCalled(fakes);
    }

    [Fact]
    public async Task Execute_ChannelMention_AnswersInThreadWithThreadNote_Slk003AndSlk010()
    {
        var fakes = Fakes.Create([Event("evt-1", "Städdag", new DateOnly(2027, 1, 11))]);

        var response = await fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None);

        Assert.True(response.ShouldReply);
        Assert.True(response.ReplyInThread);
        Assert.Equal($"{AnswerText}\n{ThreadNoteText}", response.Text);
        fakes.Idempotency.Received(1).MarkAsProcessed(MessageId);
    }

    [Fact]
    public async Task Execute_ChannelMention_UseCaseSendsAnswerOnceInThreadWithNote_Slk003AndSlk010()
    {
        var fakes = Fakes.Create([Event("evt-1", "Städdag", new DateOnly(2027, 1, 11))]);

        var response = await fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None);

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>()); // The use case sends the answer itself, exactly once, in the thread with the thread note (SLK-003, SLK-010)
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task Execute_PrivateMessage_UseCaseSendsAnswerWithoutThreadOrNote_Slk003AndSlk010()
    {
        var fakes = Fakes.Create();
        var request = new HandleSlackMessageRequest(MessageId, "member-1", false, "D-private", true, false, "d-thread-1", MemberQuestion); // A private message that carries a thread

        var response = await fakes.UseCase.ExecuteAsync(request, CancellationToken.None);

        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // A private reply has no thread note and is never threaded (SLK-003, SLK-010)
        await fakes.Slack.DidNotReceive().SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), "d-thread-1", Arg.Any<CancellationToken>());
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task Execute_PrivateMessage_AnswerOverSlackLimit_SendsExactlyTwoParts_Slk012()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: one over the per-message limit
        var fakes = Fakes.Create();
        fakes.Composer
            .ComposeAsync(Arg.Any<ConversationFacts>(), Arg.Any<CancellationToken>())
            .Returns(longAnswer);
        var sentParts = new List<SlackMessagePart>();
        fakes.Slack
            .SendMessageAsync("D-private", Arg.Do<SlackMessagePart>(part => sentParts.Add(part)), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>())
            .Returns("ts-1");

        var response = await fakes.UseCase.ExecuteAsync(PrivateMessage(), CancellationToken.None);

        await fakes.Slack.Received(2).SendMessageAsync("D-private", Arg.Any<SlackMessagePart>(), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The answer is split into exactly two sendable parts, sent in order (SLK-012)
        Assert.Equal(longAnswer, string.Concat(sentParts.SelectMany(part => part.Segments).Select(segment => segment.Content))); // The parts together carry the whole answer, in order (SLK-012)
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task Execute_PrivateMessage_AnswersComposerTextWithoutThreadNote_Slk010()
    {
        var fakes = Fakes.Create([Event("evt-1", "Städdag", new DateOnly(2027, 1, 11))]);

        var response = await fakes.UseCase.ExecuteAsync(PrivateMessage(), CancellationToken.None);

        Assert.True(response.ShouldReply);
        Assert.False(response.ReplyInThread);
        Assert.Equal(AnswerText, response.Text); // The LLM worded answer is sent unchanged
        fakes.Idempotency.Received(1).MarkAsProcessed(MessageId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Execute_PrivateMessageWithBlankText_RespondsFixedSwedishNotUnderstood_Slk008AndLlm009AndLlm011(string? text)
    {
        var fakes = Fakes.Create();

        var response = await fakes.UseCase.ExecuteAsync(PrivateMessage(text), CancellationToken.None);

        Assert.True(response.ShouldReply);
        Assert.Equal(NotUnderstoodReply.Swedish, response.Text); // The code sends the fixed Swedish text, the LLM is not involved at all
        fakes.Idempotency.Received(1).MarkAsProcessed(MessageId);
        ComposerWasNotCalled(fakes);
        CalendarWasNotCalled(fakes);
    }

    [Fact]
    public async Task Execute_ChannelMentionWithBlankText_RespondsFixedNotUnderstoodWithThreadNote_Slk008AndSlk010()
    {
        var fakes = Fakes.Create();

        var response = await fakes.UseCase.ExecuteAsync(ChannelMention(text: null), CancellationToken.None);

        Assert.True(response.ShouldReply);
        Assert.True(response.ReplyInThread);
        Assert.Equal($"{NotUnderstoodReply.Swedish}\n{ThreadNoteText}", response.Text);
    }

    [Fact]
    public async Task Execute_CalendarUnreadable_RespondsFixedRetryTextAndLogsWarning_Slk007AndSlk011AndLog001()
    {
        var fakes = Fakes.Create();
        fakes.Calendar
            .ListUpcomingEventsAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The calendar service is unreachable."));

        var response = await fakes.UseCase.ExecuteAsync(PrivateMessage(), CancellationToken.None);

        Assert.True(response.ShouldReply); // No technical error is shown to the member, only a short plain reply
        Assert.Equal(CalendarUnavailableText, response.Text);
        ComposerWasNotCalled(fakes);
        fakes.Logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object?>(),
            Arg.Is<Exception?>(ex => ex is InvalidOperationException),
            Arg.Any<Func<object?, Exception?, string>>());
    }

    [Fact]
    public async Task Execute_MemberQuestion_FetchesCalendarWindowInConfiguredZone_Cal005()
    {
        var fakes = Fakes.Create();

        await fakes.UseCase.ExecuteAsync(PrivateMessage(), CancellationToken.None);

        await fakes.Calendar.Received(1)
            .ListUpcomingEventsAsync(CalendarId, FixedNow, FixedNow.AddDays(DaysAhead), TimeZone, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_MemberQuestion_GivesComposerMemberMessageAndCalendarFacts_Llm001AndLlm007()
    {
        var fakes = Fakes.Create([Event("evt-1", "Städdag", new DateOnly(2027, 1, 11))]);
        ConversationFacts? capturedFacts = null;
        fakes.Composer
            .ComposeAsync(Arg.Do<ConversationFacts>(facts => capturedFacts = facts), Arg.Any<CancellationToken>())
            .Returns(AnswerText);

        var response = await fakes.UseCase.ExecuteAsync(PrivateMessage(), CancellationToken.None);

        Assert.Equal(AnswerText, response.Text);
        Assert.NotNull(capturedFacts);
        Assert.Equal(MemberQuestion, capturedFacts!.MemberMessage); // The member's message goes to the LLM exactly as sent
        Assert.Equal("2026-12-28", capturedFacts.TodayIsoDate); // "Today" is decided by the code in the calendar zone, never by the LLM (LLM-005)
        var factsEvent = Assert.Single(capturedFacts.Events);
        Assert.Equal("Städdag", factsEvent.Title);
    }

    [Fact]
    public async Task Execute_SlowAnswer_NoticeReplacedInThread_AnswerNotSentTwice_Slk003AndSlk004AndSlk009()
    {
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);

        var task = fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // Runs up to the notice send, then awaits the answer
        fakes.ComposerResult!.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The notice stays in the question's thread (SLK-003)
        await fakes.Slack.Received(1).UpdateMessageAsync(AppointedChannel, NoticeTs, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}" && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), Arg.Any<CancellationToken>()); // The same message becomes the answer
        Assert.False(response.ShouldReply, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
        Assert.True(response.HandlerMustNotSend);
    }

    [Fact]
    public async Task Execute_SlowAnswer_NoticeCannotBeSent_AnswerSentNormally_Slk009()
    {
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the notice send fails; the answer sends succeed

        var task = fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // The notice send fails; the use case sends the answer itself
        fakes.ComposerResult!.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The notice send is attempted and fails
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>()); // The member still gets the answer as a normal message, exactly once, in the thread with the thread note (SLK-003, SLK-010)
        await fakes.Slack.DidNotReceive().UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>()); // No notice reached Slack, so there is nothing to replace
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task Execute_SlowAnswer_PrivateMessage_NoticeCannotBeSent_AnswerSentWithoutThreadOrNote_Slk003AndSlk009()
    {
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the notice send fails; the answer sends succeed

        var task = fakes.UseCase.ExecuteAsync(PrivateMessage(), CancellationToken.None); // The notice send fails; the use case sends the answer itself
        fakes.ComposerResult!.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The notice is attempted in the DM, without a thread
        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The member still gets the answer, exactly once, without a thread and without the thread note (SLK-003, SLK-010)
        await fakes.Slack.DidNotReceive().UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>()); // No notice reached Slack, so there is nothing to replace
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task Execute_SlowAnswer_UpdateFailsDefinitely_AnswerSentOnce_Slk004AndAnn010()
    {
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackUpdateFailedException());

        var task = fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // The update failed, and Slack said so
        fakes.ComposerResult!.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The notice that was sent
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}" && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), "thread-1", Arg.Any<CancellationToken>()); // The answer, exactly once (ANN-010)
        Assert.False(response.ShouldReply, "the answer has already been sent, so a second send would be a duplicate (SLK-004)");
        Assert.True(response.HandlerMustNotSend);
    }

    [Fact]
    public async Task Execute_SlowAnswer_UpdateOutcomeUnknown_AnswerNotResent_Ann010()
    {
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The connection was dropped while updating the message."));

        var task = fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // It is unknown whether the update was applied
        fakes.ComposerResult!.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // Only the notice went out; resending could write the answer twice (ANN-010)
        Assert.False(response.ShouldReply);
        Assert.True(response.HandlerMustNotSend);
        fakes.SenderLogger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object?>(),
            Arg.Is<Exception?>(ex => ex is InvalidOperationException),
            Arg.Any<Func<object?, Exception?, string>>());
    }

    [Fact]
    public async Task Execute_SlowAnswer_UpdateFailsDefinitely_AndFallbackSendFails_FailureNoticeSentOnce_Slk014()
    {
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // The fallback answer send fails; the notice and the failure notice still go out
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackUpdateFailedException());

        var task = fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // The update failed, and Slack said so
        fakes.ComposerResult!.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}" && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), "thread-1", Arg.Any<CancellationToken>()); // The answer was attempted exactly once, and never again (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the answer likely did not arrive, in the same thread (SLK-014)
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warning = Assert.Single(
            fakes.SenderLogger.ReceivedCalls(),
            call => call.GetArguments()[3] is SlackSendFailedException);
        Assert.Contains(MessageId, LogMessage(warning)); // The failure is logged with the member's message id (LOG-001)
    }

    [Fact]
    public async Task Execute_SlowAnswer_UpdateOutcomeUnknown_FailureNoticeSentOnceNoResend_Slk014AndAnn010()
    {
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The connection was dropped while updating the message."));

        var task = fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // It is unknown whether the update was applied
        fakes.ComposerResult!.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.DidNotReceive().SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // The answer is never sent again, even though the notice is still showing (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the answer may not have arrived (SLK-014)
        Assert.False(response.ShouldReply);
        Assert.True(response.HandlerMustNotSend);
        fakes.SenderLogger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object?>(),
            Arg.Is<Exception?>(ex => ex is InvalidOperationException),
            Arg.Any<Func<object?, Exception?, string>>());
    }

    [Fact]
    public async Task Execute_SlowAnswer_ChannelAnswerExceedsLimit_FirstPartReplacesNotice_SecondSentInThreadWithNote_Slk009AndSlk010AndSlk012()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: one over the per-message limit
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);

        var task = fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // Runs up to the notice send, then awaits the answer
        fakes.ComposerResult!.TrySetResult(longAnswer);

        var response = await task;

        await fakes.Slack.Received(1).UpdateMessageAsync(AppointedChannel, NoticeTs, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown && !part.Segments[0].Content.EndsWith(ThreadNoteText, StringComparison.Ordinal)), Arg.Any<CancellationToken>()); // The first part replaces the notice (SLK-009)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), "thread-1", Arg.Any<CancellationToken>()); // The second part follows in the notice's thread, the note last (SLK-010, SLK-012)
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task Execute_SlowAnswer_PrivateAnswerExceedsLimit_PartsNeverThreadedAndWithoutNote_Slk009AndSlk010AndSlk012()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: one over the per-message limit
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);

        var request = new HandleSlackMessageRequest(MessageId, "member-1", false, "D-private", true, false, "d-thread-1", MemberQuestion); // A private message that carries a thread
        var task = fakes.UseCase.ExecuteAsync(request, CancellationToken.None); // Runs up to the notice send, then awaits the answer
        fakes.ComposerResult!.TrySetResult(longAnswer);

        var response = await task;

        await fakes.Slack.Received(1).UpdateMessageAsync("D-private", NoticeTs, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown && !part.Segments[0].Content.EndsWith(ThreadNoteText, StringComparison.Ordinal)), Arg.Any<CancellationToken>()); // The first part replaces the notice (SLK-009); a private answer has no thread note (SLK-010)
        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The follow-up part is also delivered without a thread
        await fakes.Slack.DidNotReceive().SendMessageAsync("D-private", Arg.Any<SlackMessagePart>(), Arg.Is<string?>(threadId => threadId != null), Arg.Any<CancellationToken>()); // In a DM nothing is ever posted in a thread, even if the question had one (SLK-009)
        await fakes.Slack.DidNotReceive().SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // None of the parts carries the note either (SLK-010)
        Assert.True(response.HandlerMustNotSend, "the answer is already in Slack, so the handler must not send it again (SLK-004)");
    }

    [Fact]
    public async Task Execute_SlowAnswer_UpdateFailsDefinitely_LongAnswerSentOnceInOrder_Slk009AndSlk012AndAnn010()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: spans two parts
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackUpdateFailedException());

        var task = fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // The update failed, and Slack said so
        fakes.ComposerResult!.TrySetResult(longAnswer);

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
    public async Task Execute_SlowAnswer_UpdateOutcomeUnknown_LongAnswerNotResent_Ann010()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: spans two parts
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The connection was dropped while updating the message."));

        var task = fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // It is unknown whether the update was applied
        fakes.ComposerResult!.TrySetResult(longAnswer);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // Only the notice went out
        await fakes.Slack.DidNotReceive().SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // Resending could write the answer twice (ANN-010)
        Assert.False(response.ShouldReply);
        Assert.True(response.HandlerMustNotSend);
        fakes.SenderLogger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object?>(),
            Arg.Is<Exception?>(ex => ex is InvalidOperationException),
            Arg.Any<Func<object?, Exception?, string>>());
    }

    [Fact]
    public async Task Execute_SlowAnswer_SecondPartSendFails_FirstPartKeptNoResendOneWarning_Slk004AndSlk014()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: two parts
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the second part send fails (SLK-004)

        var task = fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // Runs up to the notice send, then awaits the answer
        fakes.ComposerResult!.TrySetResult(longAnswer);

        var response = await task; // A failed later part must not abort the handler

        await fakes.Slack.Received(1).UpdateMessageAsync(AppointedChannel, NoticeTs, Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>()); // The first part still replaces the notice (SLK-009)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), "thread-1", Arg.Any<CancellationToken>()); // The failed part is attempted exactly once and never resent (SLK-004)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the whole answer did not arrive (SLK-014)
        Assert.False(response.ShouldReply);
        Assert.True(response.HandlerMustNotSend, "the first part is already in Slack, so the handler must not send any part again (SLK-004)");

        var warning = Assert.Single(
            fakes.SenderLogger.ReceivedCalls(),
            call => call.GetArguments()[0] is LogLevel level && level == LogLevel.Warning && LogMessage(call).Contains("a later part"));
        Assert.IsType<SlackSendFailedException>(warning.GetArguments()[3]); // The failure is named, not swallowed
        Assert.Contains(MessageId, LogMessage(warning)); // The warning names the member's message (SLK-004)
    }

    [Fact]
    public async Task Execute_SlowAnswer_UpdateFailsDefinitely_SecondPartSendFails_OneWarningPerFailure_Slk004AndSlk014()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: two parts
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);
        fakes.Slack
            .UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackUpdateFailedException()); // The update definitely did not happen (ANN-010)
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the second part send fails (SLK-004)

        var task = fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None);
        fakes.ComposerResult!.TrySetResult(longAnswer);

        var response = await task; // Two failed sends must not abort the handler

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown && !part.Segments[0].Content.Contains(ThreadNoteText)), "thread-1", Arg.Any<CancellationToken>()); // The first part, sent as a new message, goes out exactly once (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), "thread-1", Arg.Any<CancellationToken>()); // The failed part is attempted exactly once and never resent (SLK-004)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the whole answer did not arrive (SLK-014)
        Assert.False(response.ShouldReply, "the first part is already in Slack, so the handler must not send any part again (SLK-004)");
        Assert.True(response.HandlerMustNotSend);

        var warning = Assert.Single(
            fakes.SenderLogger.ReceivedCalls(),
            call => call.GetArguments()[0] is LogLevel level && level == LogLevel.Warning && LogMessage(call).Contains("a later part"));
        Assert.IsType<SlackSendFailedException>(warning.GetArguments()[3]); // The part failure is named, not swallowed
        Assert.Contains(MessageId, LogMessage(warning)); // The warning names the member's message (SLK-004)
        fakes.SenderLogger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object?>(),
            Arg.Is<Exception?>(ex => ex is SlackUpdateFailedException),
            Arg.Any<Func<object?, Exception?, string>>()); // The separate warning for the failed update (ANN-010)
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(false, $"\n{ThreadNoteText}")]
    public async Task Execute_SlowAnswer_CalendarFailsAfterNotice_NoticeReplacedWithFallbackText_Slk009AndSlk011(
        bool isPrivateMessage,
        string threadSuffix)
    {
        var fakes = Fakes.Create(expiredWindow: true, deferCalendar: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);

        var request = isPrivateMessage ? PrivateMessage() : ChannelMention();
        var task = fakes.UseCase.ExecuteAsync(request, CancellationToken.None); // The notice is out; then the calendar read fails
        fakes.CalendarResult!.TrySetException(new InvalidOperationException("The calendar service is unreachable."));

        var response = await task;

        await fakes.Slack.Received(1).UpdateMessageAsync(request.ChannelId, NoticeTs, Arg.Is<SlackMessagePart>(p => p.Text == CalendarUnavailableText + threadSuffix && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), Arg.Any<CancellationToken>()); // The notice is replaced even on a failed answer
        Assert.False(response.ShouldReply, "the reply is already in Slack");
        Assert.True(response.HandlerMustNotSend);
        ComposerWasNotCalled(fakes); // The calendar failure short-circuits the answer before the LLM is called
        fakes.Logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object?>(),
            Arg.Is<Exception?>(ex => ex is InvalidOperationException),
            Arg.Any<Func<object?, Exception?, string>>());
    }

    [Fact]
    public async Task Execute_SlowAnswer_PrivateMessage_NoticeNotInThreadAndTextWithoutNote_Slk009AndSlk010()
    {
        var fakes = Fakes.Create(expiredWindow: true, deferComposer: true);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(NoticeTs);

        var request = new HandleSlackMessageRequest(MessageId, "member-1", false, "D-private", true, false, "d-thread-1", MemberQuestion);
        var task = fakes.UseCase.ExecuteAsync(request, CancellationToken.None); // A private message that carries a thread
        fakes.ComposerResult!.TrySetResult(AnswerText);

        var response = await task;

        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // In a DM the notice is never threaded, even if the question had a thread
        await fakes.Slack.DidNotReceive().SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "d-thread-1", Arg.Any<CancellationToken>());
        await fakes.Slack.Received(1).UpdateMessageAsync("D-private", NoticeTs, Arg.Is<SlackMessagePart>(p => p.Text == AnswerText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), Arg.Any<CancellationToken>()); // A private reply has no thread note (SLK-010)
        Assert.False(response.ShouldReply);
        Assert.True(response.HandlerMustNotSend);
    }

    [Fact]
    public async Task Execute_FastAnswer_NoticeNotPostedOrUpdated_Slk009()
    {
        var fakes = Fakes.Create();

        var response = await fakes.UseCase.ExecuteAsync(PrivateMessage(), CancellationToken.None);

        Assert.True(response.ShouldReply);
        Assert.Equal(AnswerText, response.Text);
        await fakes.Slack.DidNotReceive().SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(p => p.Text == SlowAnswerNoticeText), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // The answer itself is sent, but never the slow-answer notice
        await fakes.Slack.DidNotReceive().UpdateMessageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<CancellationToken>()); // A quick answer never leaves a notice behind
    }

    [Fact]
    public async Task Execute_FastAnswer_SecondPartSendFails_NoResendOneWarning_Slk004AndSlk014()
    {
        string longAnswer = new('a', SlackMessageFormatter.MaxMarkdownCharacters + 1); // 12,001 characters: two parts
        var fakes = Fakes.Create();
        fakes.Composer
            .ComposeAsync(Arg.Any<ConversationFacts>(), Arg.Any<CancellationToken>())
            .Returns(longAnswer); // The quick answer still spans two parts
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the second part send fails (SLK-004)

        var response = await fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // The handler must not throw

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Kind == SlackMessageSegmentKind.Markdown && !part.Segments[0].Content.Contains(ThreadNoteText)), "thread-1", Arg.Any<CancellationToken>()); // The first part was sent in the thread (SLK-003, SLK-012)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(part => part.Segments.Count == 1 && part.Segments[0].Content.EndsWith($"\n{ThreadNoteText}", StringComparison.Ordinal)), "thread-1", Arg.Any<CancellationToken>()); // The failed part is attempted exactly once and never resent (SLK-004)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the whole answer did not arrive (SLK-014)
        Assert.True(response.ShouldReply);
        Assert.True(response.ReplyInThread);
        Assert.True(response.HandlerMustNotSend, "the first part is already in Slack, so the handler must not send any part again (SLK-004)");

        var warning = Assert.Single(
            fakes.SenderLogger.ReceivedCalls(),
            call => call.GetArguments()[0] is LogLevel level && level == LogLevel.Warning && LogMessage(call).Contains("a later part"));
        Assert.IsType<SlackSendFailedException>(warning.GetArguments()[3]); // The failure is named, not swallowed
        Assert.Contains(MessageId, LogMessage(warning)); // The warning names the member's message (SLK-004)
    }

    [Fact]
    public async Task Execute_FastAnswer_FirstPartSendFailsDefinitely_FailureNoticeSentOnceNoException_Slk014()
    {
        var fakes = Fakes.Create();
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the answer send fails; the failure notice still goes out

        var response = await fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // A send failure must not escape to the handler

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}" && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), "thread-1", Arg.Any<CancellationToken>()); // The answer was attempted exactly once (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the answer likely did not arrive, in the same thread (SLK-014)
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warning = Assert.Single(
            fakes.SenderLogger.ReceivedCalls(),
            call => call.GetArguments()[3] is SlackSendFailedException);
        Assert.Contains(MessageId, LogMessage(warning)); // The failure is logged with the member's message id (LOG-001)
    }

    [Fact]
    public async Task Execute_FastAnswer_FirstPartSendOutcomeUnknown_FailureNoticeSentOnceNoException_Slk014AndAnn010()
    {
        var fakes = Fakes.Create();
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The send dropped mid-flight.")); // It is unknown whether Slack kept the message

        var response = await fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // A send failure must not escape to the handler

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}" && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), "thread-1", Arg.Any<CancellationToken>()); // The answer was attempted exactly once (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The member is told the answer may not have arrived (SLK-014)
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warning = Assert.Single(
            fakes.SenderLogger.ReceivedCalls(),
            call => call.GetArguments()[3] is InvalidOperationException);
        Assert.Contains(MessageId, LogMessage(warning));
    }

    [Fact]
    public async Task Execute_FastAnswer_FirstPartAndNoticeSendBothFail_OnlyLoggedNoException_Slk014AndLog001()
    {
        var fakes = Fakes.Create();
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // The failure notice itself cannot be sent either
        fakes.Slack
            .SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException());

        var response = await fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None); // Neither failure may escape to the handler

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), "thread-1", Arg.Any<CancellationToken>()); // The notice was attempted exactly once
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warnings = fakes.SenderLogger
            .ReceivedCalls()
            .Where(call => call.GetArguments()[0] is LogLevel level && level == LogLevel.Warning)
            .ToList();
        Assert.Equal(2, warnings.Count); // Both failures are recorded, not swallowed
        Assert.All(warnings, warning => Assert.Contains(MessageId, LogMessage(warning)));
    }

    [Fact]
    public async Task Execute_FastAnswer_PrivateMessage_FirstPartSendFails_FailureNoticeSentInDmNotThreaded_Slk014AndSlk009()
    {
        var fakes = Fakes.Create();
        var request = new HandleSlackMessageRequest(MessageId, "member-1", false, "D-private", true, false, "d-thread-1", MemberQuestion);
        fakes.Slack
            .SendMessageAsync(request.ChannelId, Arg.Is<SlackMessagePart>(p => p.Text == AnswerText), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException()); // Only the answer send fails; the failure notice still goes out

        var response = await fakes.UseCase.ExecuteAsync(request, CancellationToken.None); // A send failure must not escape to the handler

        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.Markdown), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // The answer was attempted exactly once (ANN-010)
        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText && p.Segments.Count == 1 && p.Segments[0].Kind == SlackMessageSegmentKind.PlainText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The notice stays in the conversation, even though the question arrived in a thread (SLK-014, SLK-009)
        await fakes.Slack.DidNotReceive().SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerFailureNoticeText), "d-thread-1", Arg.Any<CancellationToken>());
        Assert.False(response.ShouldReply, "no answer is in Slack; the handler must not send one");
        Assert.True(response.HandlerMustNotSend);

        var warning = Assert.Single(
            fakes.SenderLogger.ReceivedCalls(),
            call => call.GetArguments()[3] is SlackSendFailedException);
        Assert.Contains(MessageId, LogMessage(warning)); // The failure is logged with the member's message id (LOG-001)
    }

    private static void ComposerWasNotCalled(Fakes fakes)
    {
        fakes.Composer.DidNotReceive().ComposeAsync(Arg.Any<ConversationFacts>(), Arg.Any<CancellationToken>());
    }

    private static void CalendarWasNotCalled(Fakes fakes)
    {
        fakes.Calendar.DidNotReceive().ListUpcomingEventsAsync(
            Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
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

    private static HandleSlackMessageRequest BotMessage()
    {
        return new(MessageId, "bot-1", true, AppointedChannel, false, false, null, MemberQuestion);
    }

    private static HandleSlackMessageRequest ChannelMention(string? text = MemberQuestion, bool isMention = true)
    {
        return new(MessageId, "member-1", false, AppointedChannel, false, isMention, "thread-1", text);
    }

    private static HandleSlackMessageRequest PrivateMessage(string? text = MemberQuestion)
    {
        return new(MessageId, "member-1", false, "D-private", true, false, null, text);
    }

    private static CalendarEvent Event(string id, string summary, DateOnly day)
    {
        return new()
        {
            Id = id,
            Summary = summary,
            Created = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero),
            Status = EventStatus.Confirmed,
            Location = "Föreningshuset",
            Start = new EventTime { Date = day, Time = new TimeOnly(18, 0), TimeZone = TimeZone },
            End = new EventTime { Date = day, Time = new TimeOnly(20, 0), TimeZone = TimeZone },
        };
    }

    private sealed class Fakes
    {
        private Fakes(
            IMessageIdempotencyService idempotency,
            ISlackClient slack,
            ICalendarClient calendar,
            IConversationAnswerComposer composer,
            ILogger<HandleSlackMessageUseCase> logger,
            ILogger<SendSlackAnswer> senderLogger,
            TaskCompletionSource<string>? composerResult,
            TaskCompletionSource<IReadOnlyList<CalendarEvent>>? calendarResult,
            HandleSlackMessageUseCase useCase)
        {
            Idempotency = idempotency;
            Slack = slack;
            Calendar = calendar;
            Composer = composer;
            Logger = logger;
            SenderLogger = senderLogger;
            ComposerResult = composerResult;
            CalendarResult = calendarResult;
            UseCase = useCase;
        }

        public IMessageIdempotencyService Idempotency { get; }

        public ISlackClient Slack { get; }

        public ICalendarClient Calendar { get; }

        public IConversationAnswerComposer Composer { get; }

        public ILogger<HandleSlackMessageUseCase> Logger { get; }

        public ILogger<SendSlackAnswer> SenderLogger { get; }

        public HandleSlackMessageUseCase UseCase { get; }

        /// <summary>
        /// Completes the deferred LLM answer once the test has started
        /// <see cref="HandleSlackMessageUseCase.ExecuteAsync"/> and it is awaiting it.
        /// </summary>
        public TaskCompletionSource<string>? ComposerResult { get; }

        /// <summary>
        /// Completes the deferred calendar read once the test has started
        /// <see cref="HandleSlackMessageUseCase.ExecuteAsync"/> and it is awaiting it.
        /// </summary>
        public TaskCompletionSource<IReadOnlyList<CalendarEvent>>? CalendarResult { get; }

        public static Fakes Create(
            IReadOnlyList<CalendarEvent>? events = null,
            bool alreadyProcessed = false,
            bool expiredWindow = false,
            bool deferComposer = false,
            bool deferCalendar = false)
        {
            var idempotency = Substitute.For<IMessageIdempotencyService>();
            idempotency.HasBeenProcessed(Arg.Any<string>()).Returns(alreadyProcessed);

            var slackConfig = Substitute.For<ISlackConfiguration>();
            slackConfig.AppointedChannelId.Returns(AppointedChannel);

            var slack = Substitute.For<ISlackClient>();

            var calendarConfig = Substitute.For<ICalendarConfiguration>();
            calendarConfig.CalendarId.Returns(CalendarId);
            calendarConfig.TimeZone.Returns(TimeZone);
            calendarConfig.DaysAhead.Returns(DaysAhead);

            TaskCompletionSource<IReadOnlyList<CalendarEvent>>? calendarResult = null;
            var calendar = Substitute.For<ICalendarClient>();
            if (deferCalendar)
            {
                // Test-only: the calendar read does not complete until the test completes it
                calendarResult = new TaskCompletionSource<IReadOnlyList<CalendarEvent>>();
                calendar
                    .ListUpcomingEventsAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                    .Returns(calendarResult.Task);
            }
            else
            {
                calendar
                    .ListUpcomingEventsAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                    .Returns(events ?? Array.Empty<CalendarEvent>());
            }

            TaskCompletionSource<string>? composerResult = null;
            var composer = Substitute.For<IConversationAnswerComposer>();
            if (deferComposer)
            {
                // Test-only: the LLM answer does not complete until the test completes it
                composerResult = new TaskCompletionSource<string>();
                composer
                    .ComposeAsync(Arg.Any<ConversationFacts>(), Arg.Any<CancellationToken>())
                    .Returns(composerResult.Task);
            }
            else
            {
                composer
                    .ComposeAsync(Arg.Any<ConversationFacts>(), Arg.Any<CancellationToken>())
                    .Returns(AnswerText);
            }

            var logger = Substitute.For<ILogger<HandleSlackMessageUseCase>>();
            var senderLogger = Substitute.For<ILogger<SendSlackAnswer>>();
            TimeProvider timeProvider = expiredWindow ? new ExpiredWindowTimeProvider() : new FixedTimeProvider(FixedNow);

            var sender = new SendSlackAnswer(slack, timeProvider, senderLogger);
            var useCase = new HandleSlackMessageUseCase(
                idempotency,
                slackConfig,
                calendarConfig,
                calendar,
                composer,
                timeProvider,
                logger,
                sender);

            return new Fakes(idempotency, slack, calendar, composer, logger, senderLogger, composerResult, calendarResult, useCase);
        }
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FixedTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return _utcNow;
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
