using Microsoft.Extensions.Logging;
using NSubstitute;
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
    private const string NoticeTs = "1735000000.123456";

    [Fact]
    public async Task Execute_BotMessage_IgnoresWithoutReply_Slk005()
    {
        var fakes = Fakes.Create();

        var response = await fakes.UseCase.ExecuteAsync(BotMessage(), CancellationToken.None);

        Assert.False(response.ShouldReply);
        await fakes.Slack.DidNotReceive().SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // Nothing is sent to Slack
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
        await fakes.Slack.DidNotReceive().SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // Nothing is sent to Slack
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
        await fakes.Slack.DidNotReceive().SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // Nothing is sent to Slack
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
        await fakes.Slack.DidNotReceive().SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()); // Nothing is sent to Slack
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
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>()); // The answer is sent in the thread with the thread note (SLK-003, SLK-010)
        fakes.Idempotency.Received(1).MarkAsProcessed(MessageId);
    }

    [Fact]
    public async Task Execute_ChannelMention_UseCaseSendsAnswerOnceInThreadWithNote_Slk003AndSlk010()
    {
        var fakes = Fakes.Create([Event("evt-1", "Städdag", new DateOnly(2027, 1, 11))]);

        var response = await fakes.UseCase.ExecuteAsync(ChannelMention(), CancellationToken.None);

        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{AnswerText}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>()); // The use case sends the answer itself, exactly once, in the thread with the thread note (SLK-003, SLK-010)
    }

    [Fact]
    public async Task Execute_PrivateMessage_UseCaseSendsAnswerWithoutThreadOrNote_Slk003AndSlk010()
    {
        var fakes = Fakes.Create();
        var request = new HandleSlackMessageRequest(MessageId, "member-1", false, "D-private", true, false, "d-thread-1", MemberQuestion); // A private message that carries a thread

        var response = await fakes.UseCase.ExecuteAsync(request, CancellationToken.None);

        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // A private reply has no thread note and is never threaded (SLK-003, SLK-010)
        await fakes.Slack.DidNotReceive().SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), "d-thread-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_PrivateMessage_AnswersComposerTextWithoutThreadNote_Slk010()
    {
        var fakes = Fakes.Create([Event("evt-1", "Städdag", new DateOnly(2027, 1, 11))]);

        var response = await fakes.UseCase.ExecuteAsync(PrivateMessage(), CancellationToken.None);

        Assert.True(response.ShouldReply);
        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The LLM worded answer is sent unchanged, without a thread note (SLK-010)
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
        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == NotUnderstoodReply.Swedish), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The code sends the fixed Swedish text, the LLM is not involved at all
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
        await fakes.Slack.Received(1).SendMessageAsync(AppointedChannel, Arg.Is<SlackMessagePart>(p => p.Text == $"{NotUnderstoodReply.Swedish}\n{ThreadNoteText}"), "thread-1", Arg.Any<CancellationToken>()); // The fixed Swedish text is sent in the thread with the thread note (SLK-010)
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
        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == CalendarUnavailableText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The fixed retry text is sent in the DM, without a thread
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

        await fakes.UseCase.ExecuteAsync(PrivateMessage(), CancellationToken.None);

        await fakes.Slack.Received(1).SendMessageAsync("D-private", Arg.Is<SlackMessagePart>(p => p.Text == AnswerText), Arg.Is<string?>(threadId => threadId == null), Arg.Any<CancellationToken>()); // The LLM worded answer is sent in the DM, without a thread note
        Assert.NotNull(capturedFacts);
        Assert.Equal(MemberQuestion, capturedFacts!.MemberMessage); // The member's message goes to the LLM exactly as sent
        Assert.Equal("2026-12-28", capturedFacts.TodayIsoDate); // "Today" is decided by the code in the calendar zone, never by the LLM (LLM-005)
        var factsEvent = Assert.Single(capturedFacts.Events);
        Assert.Equal("Städdag", factsEvent.Title);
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
        ComposerWasNotCalled(fakes); // The calendar failure short-circuits the answer before the LLM is called
        fakes.Logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Any<EventId>(),
            Arg.Any<object?>(),
            Arg.Is<Exception?>(ex => ex is InvalidOperationException),
            Arg.Any<Func<object?, Exception?, string>>());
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
            TaskCompletionSource<IReadOnlyList<CalendarEvent>>? calendarResult,
            HandleSlackMessageUseCase useCase)
        {
            Idempotency = idempotency;
            Slack = slack;
            Calendar = calendar;
            Composer = composer;
            Logger = logger;
            CalendarResult = calendarResult;
            UseCase = useCase;
        }

        public IMessageIdempotencyService Idempotency { get; }

        public ISlackClient Slack { get; }

        public ICalendarClient Calendar { get; }

        public IConversationAnswerComposer Composer { get; }

        public ILogger<HandleSlackMessageUseCase> Logger { get; }

        public HandleSlackMessageUseCase UseCase { get; }

        /// <summary>
        /// Completes the deferred calendar read once the test has started
        /// <see cref="HandleSlackMessageUseCase.ExecuteAsync"/> and it is awaiting it.
        /// </summary>
        public TaskCompletionSource<IReadOnlyList<CalendarEvent>>? CalendarResult { get; }

        public static Fakes Create(
            IReadOnlyList<CalendarEvent>? events = null,
            bool alreadyProcessed = false,
            bool expiredWindow = false,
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

            var composer = Substitute.For<IConversationAnswerComposer>();
            composer
                .ComposeAsync(Arg.Any<ConversationFacts>(), Arg.Any<CancellationToken>())
                .Returns(AnswerText);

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

            return new Fakes(idempotency, slack, calendar, composer, logger, calendarResult, useCase);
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
