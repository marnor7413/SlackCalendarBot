using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents.Persistence;
using SlackCalendarBot.Application.Messages;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Domain.Events;
using Xunit;

namespace SlackCalendarBot.Application.Tests.Features.AnnounceUpcomingEvents;

public sealed class SendAnnouncementsTests
{
    private const string CalendarId = "cal-1";
    private const string Timezone = "Europe/Stockholm";
    private const string Channel = "C-announcement";
    private const string EventId = "evt-1";

    // The event starts at 12:00 this day, which is within the one-hour window.
    private const string StartAsText = "2026-12-30 12:00";

    // 11:00 in Europe/Stockholm: the OneHour reminder for the 12:00 event is due,
    // and the 09:00 threshold for due-day registration reminders has passed.
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExecuteAsync_DueReminder_SavesAsPendingSendsItAndMarksItSent()
    {
        var text = "Det är teammeeting klockan 12:00.";
        SentReminder? saved = null;
        var fakes = Fakes.Create([DueEvent()]);
        fakes.SentReminders
            .SavePendingReminderAsync(Arg.Any<SentReminder>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                saved = callInfo.Arg<SentReminder>();
                return true;
            });
        fakes.Composer
            .ComposeAsync(Arg.Any<ReminderFacts>(), Arg.Any<CancellationToken>())
            .Returns(text);

        await fakes.UseCase.ExecuteAsync(CalendarId, 5, Timezone, CancellationToken.None);

        Assert.NotNull(saved);
        Assert.Equal(EventId, saved!.EventId);
        Assert.Equal("Teammeeting", saved.EventName); // ANN-014: the stored reminder carries the event name
        Assert.Equal(StartAsText, saved.StartAsText);
        Assert.Equal(ReminderType.OneHour, saved.Type);
        Assert.Equal(SentReminderStatus.Pending, saved.Status);
        Assert.Equal(FixedNow, saved.CreatedAtUtc);
        Assert.Null(saved.SentAtUtc);
        await fakes.Calendar.Received(1).ListUpcomingEventsAsync(CalendarId, FixedNow, FixedNow.AddDays(5), Timezone, Arg.Any<CancellationToken>());
        await fakes.Slack.Received(1).SendMessageAsync(Channel, Arg.Is<SlackMessagePart>(IsPlainTextPart(text)), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await fakes.SentReminders.Received(1).MarkAsSentAsync(EventId, StartAsText, ReminderType.OneHour, Arg.Any<CancellationToken>());
        await fakes.SentReminders.DidNotReceive().RemovePendingReminderAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ReminderType>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_DefiniteSendFailure_RemovesPendingRowSoANextPollCanTryAgain_ANN010()
    {
        var fakes = Fakes.Create([DueEvent()]);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException());

        await fakes.UseCase.ExecuteAsync(CalendarId, 5, Timezone, CancellationToken.None);

        await fakes.Slack.Received(1).SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await fakes.SentReminders.Received(1).RemovePendingReminderAsync(EventId, StartAsText, ReminderType.OneHour, Arg.Any<CancellationToken>());
        await fakes.SentReminders.DidNotReceive().MarkAsSentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ReminderType>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_UnknownSendOutcome_LeavesRowPendingAndNeverResends_ANN010()
    {
        var fakes = Fakes.Create([DueEvent()]);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The connection was dropped before a response."));

        // The cycle must end normally; the row stays Pending and the reminder is never resent (ANN-010).
        await fakes.UseCase.ExecuteAsync(CalendarId, 5, Timezone, CancellationToken.None);

        await fakes.Slack.Received(1).SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await fakes.SentReminders.DidNotReceive().RemovePendingReminderAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ReminderType>(), Arg.Any<CancellationToken>());
        await fakes.SentReminders.DidNotReceive().MarkAsSentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ReminderType>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_PendingRowAlreadyStored_DoesNotSendTheReminderAgain_ANN010()
    {
        // A previous run saved the reminder as Pending and its send outcome is still unknown (ANN-010).
        var history = new[]
        {
            new SentReminder
            {
                EventId = EventId,
                EventName = "Teammeeting",
                StartAsText = StartAsText,
                Type = ReminderType.OneHour,
                Status = SentReminderStatus.Pending,
                CreatedAtUtc = FixedNow.AddHours(-1),
            },
        };
        var fakes = Fakes.Create([DueEvent()], history);

        await fakes.UseCase.ExecuteAsync(CalendarId, 5, Timezone, CancellationToken.None);

        await fakes.SentReminders.DidNotReceive().SavePendingReminderAsync(Arg.Any<SentReminder>(), Arg.Any<CancellationToken>());
        await fakes.Composer.DidNotReceive().ComposeAsync(Arg.Any<ReminderFacts>(), Arg.Any<CancellationToken>());
        await fakes.Slack.DidNotReceive().SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_RowAlreadyRecorded_DoesNotComposeOrSend_ANN004()
    {
        // The store says the reminder is already recorded (ANN-004), so nothing may be composed or sent.
        var fakes = Fakes.Create([DueEvent()], reservationSucceeds: false);

        await fakes.UseCase.ExecuteAsync(CalendarId, 5, Timezone, CancellationToken.None);

        await fakes.SentReminders.Received(1).SavePendingReminderAsync(Arg.Any<SentReminder>(), Arg.Any<CancellationToken>());
        await fakes.Composer.DidNotReceive().ComposeAsync(Arg.Any<ReminderFacts>(), Arg.Any<CancellationToken>());
        await fakes.Slack.DidNotReceive().SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await fakes.SentReminders.DidNotReceive().MarkAsSentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ReminderType>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_CancellationDuringSend_PropagatesCancellation()
    {
        var fakes = Fakes.Create([DueEvent()]);
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Any<SlackMessagePart>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());

        // A cancelled send is neither a definite failure to retry (ANN-010) nor an unknown
        // outcome to keep pending: it is the caller asking the cycle to stop, so it reaches them.
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await fakes.UseCase.ExecuteAsync(CalendarId, 5, Timezone, CancellationToken.None));

        await fakes.SentReminders.DidNotReceive().RemovePendingReminderAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ReminderType>(), Arg.Any<CancellationToken>());
        await fakes.SentReminders.DidNotReceive().MarkAsSentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ReminderType>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_DefiniteFailureOfOneReminder_StillSendsTheRest()
    {
        // The event has a registration deadline due today, so two reminders are due:
        // OneHour first, then RegistrationDeadline (keyed on the deadline date).
        var fakes = Fakes.Create([DueEvent(new DateOnly(2026, 12, 30))]);
        var composedTypes = new List<ReminderType>();
        fakes.Composer
            .ComposeAsync(Arg.Any<ReminderFacts>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                composedTypes.Add(callInfo.Arg<ReminderFacts>().Type);
                return callInfo.Arg<ReminderFacts>().Type.ToString();
            });
        fakes.Slack
            .SendMessageAsync(Channel, Arg.Is<SlackMessagePart>(IsPlainTextPart("OneHour")), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SlackSendFailedException());

        await fakes.UseCase.ExecuteAsync(CalendarId, 5, Timezone, CancellationToken.None);

        Assert.Equal(new[] { ReminderType.OneHour, ReminderType.RegistrationDeadline }, composedTypes);
        await fakes.SentReminders.Received(1).RemovePendingReminderAsync(EventId, StartAsText, ReminderType.OneHour, Arg.Any<CancellationToken>());
        await fakes.Slack.Received(1).SendMessageAsync(Channel, Arg.Is<SlackMessagePart>(IsPlainTextPart("RegistrationDeadline")), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await fakes.SentReminders.Received(1).MarkAsSentAsync(EventId, "2026-12-30", ReminderType.RegistrationDeadline, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_DueReminderWithMentionAndAmpersand_StripsMentionAndEscapesAmpersandInText_Slk013()
    {
        // A reminder is calendar data: the mention must not survive to Slack (SLK-013), and the
        // message's text escapes & exactly once (SLK-012).
        var fakes = Fakes.Create([DueEvent()]);
        fakes.Composer
            .ComposeAsync(Arg.Any<ReminderFacts>(), Arg.Any<CancellationToken>())
            .Returns("Fika & <!channel>");
        var sent = new List<SlackMessagePart>();
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Do<SlackMessagePart>(part => sent.Add(part)), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns("ts-1");

        await fakes.UseCase.ExecuteAsync(CalendarId, 5, Timezone, CancellationToken.None);

        var part = Assert.Single(sent);
        Assert.Equal(SlackMessageSegmentKind.PlainText, part.Segments[0].Kind); // still plain (SLK-013)
        Assert.Equal("Fika & ", part.Segments[0].Content); // the token is removed, its separator stays (SLK-013)
        Assert.Equal("Fika &amp; ", part.Text); // & escaped exactly once (SLK-012)
    }

    [Fact]
    public async Task ExecuteAsync_DueReminderJustOverSectionLimit_SendsSeveralPlainSegmentsKeepingWholeText_Slk012()
    {
        // The member always gets the complete reminder (SLK-012); over the section limit it
        // continues in the next section of the same message, still plain (SLK-013).
        var reminder = new string('b', SlackMessageFormatter.MaxSectionCharacters + 1);
        var fakes = Fakes.Create([DueEvent()]);
        fakes.Composer
            .ComposeAsync(Arg.Any<ReminderFacts>(), Arg.Any<CancellationToken>())
            .Returns(reminder);
        var sent = new List<SlackMessagePart>();
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Do<SlackMessagePart>(part => sent.Add(part)), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns("ts-1");

        await fakes.UseCase.ExecuteAsync(CalendarId, 5, Timezone, CancellationToken.None);

        var part = Assert.Single(sent);
        Assert.Equal(2, part.Segments.Count);
        Assert.All(part.Segments, segment => Assert.Equal(SlackMessageSegmentKind.PlainText, segment.Kind));
        Assert.Equal(reminder, string.Concat(part.Segments.Select(segment => segment.Content))); // nothing is left out (SLK-012)
    }

    [Fact]
    public async Task ExecuteAsync_DueReminderWithManyAmpersands_KeepsMessageTextWithinLimit_Slk012()
    {
        // & becomes &amp; before the 4,000-character limit is applied (SLK-012): 1,000
        // ampersands are 5,000 characters escaped and must be trimmed with "...".
        var fakes = Fakes.Create([DueEvent()]);
        fakes.Composer
            .ComposeAsync(Arg.Any<ReminderFacts>(), Arg.Any<CancellationToken>())
            .Returns(new string('&', 1_000));
        var sent = new List<SlackMessagePart>();
        fakes.Slack
            .SendMessageAsync(Arg.Any<string>(), Arg.Do<SlackMessagePart>(part => sent.Add(part)), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns("ts-1");

        await fakes.UseCase.ExecuteAsync(CalendarId, 5, Timezone, CancellationToken.None);

        var part = Assert.Single(sent);
        Assert.True(part.Text.Length <= SlackMessageFormatter.MaxMessageTextCharacters);
        Assert.EndsWith("amp;...", part.Text); // trimmed on a complete escape, never a dangling &… (SLK-012)
    }

    // A reminder is calendar data, so it is sent as plain-text segment(s) (SLK-013); the tests
    // that use this helper send short reminders, so the part has exactly one segment.
    private static System.Linq.Expressions.Expression<System.Predicate<SlackMessagePart>> IsPlainTextPart(string text)
        => part =>
            part.Text == text &&
            part.Segments.Count == 1 &&
            part.Segments[0].Kind == SlackMessageSegmentKind.PlainText &&
            part.Segments[0].Content == text;

    private static CalendarEvent DueEvent(DateOnly? registrationDeadline = null) => new()
    {
        Id = EventId,
        Summary = "Teammeeting",
        Created = FixedNow.AddDays(-10),
        Status = EventStatus.Confirmed,
        Start = new EventTime { Date = new DateOnly(2026, 12, 30), Time = new TimeOnly(12, 0), TimeZone = Timezone },
        End = new EventTime { Date = new DateOnly(2026, 12, 30), Time = new TimeOnly(13, 0), TimeZone = Timezone },
        RegistrationDeadline = registrationDeadline,
    };

    private sealed class Fakes
    {
        private Fakes(
            ICalendarClient calendar,
            ISentReminderRepository sentReminders,
            IReminderTextComposer composer,
            ISlackClient slack,
            SendAnnouncements useCase)
        {
            Calendar = calendar;
            SentReminders = sentReminders;
            Composer = composer;
            Slack = slack;
            UseCase = useCase;
        }

        public ICalendarClient Calendar { get; }

        public ISentReminderRepository SentReminders { get; }

        public IReminderTextComposer Composer { get; }

        public ISlackClient Slack { get; }

        public SendAnnouncements UseCase { get; }

        public static Fakes Create(IReadOnlyList<CalendarEvent> events, IReadOnlyList<SentReminder>? history = null, bool reservationSucceeds = true)
        {
            var calendar = Substitute.For<ICalendarClient>();
            calendar
                .ListUpcomingEventsAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(events);

            IReadOnlyList<SentReminder> stored = history ?? Array.Empty<SentReminder>();
            var sentReminders = Substitute.For<ISentReminderRepository>();
            sentReminders
                .GetRemindersForEventsAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
                .Returns(stored);
            sentReminders
                .SavePendingReminderAsync(Arg.Any<SentReminder>(), Arg.Any<CancellationToken>())
                .Returns(reservationSucceeds);

            var composer = Substitute.For<IReminderTextComposer>();
            var slack = Substitute.For<ISlackClient>();

            var slackConfiguration = Substitute.For<ISlackConfiguration>();
            slackConfiguration.AppointedChannelId.Returns(Channel);

            var useCase = new SendAnnouncements(
                calendar,
                sentReminders,
                composer,
                slack,
                slackConfiguration,
                new FixedTimeProvider(FixedNow),
                Substitute.For<ILogger<SendAnnouncements>>());

            return new Fakes(calendar, sentReminders, composer, slack, useCase);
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
}
