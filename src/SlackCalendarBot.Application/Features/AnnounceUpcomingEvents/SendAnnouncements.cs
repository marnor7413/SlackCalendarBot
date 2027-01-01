using Microsoft.Extensions.Logging;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents.Persistence;
using SlackCalendarBot.Application.Messages;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;

/// <summary>
/// Runs one announcement cycle: lists the upcoming events, runs the due slice, and for
/// each due reminder saves it as Pending, composes the text (ANN-013), sends it to the
/// appointed Slack channel and marks it Sent. A definite send failure removes the Pending
/// row so the next poll can try again; an unknown outcome keeps it Pending, so the
/// reminder is never resent (ANN-010).
/// </summary>
public sealed class SendAnnouncements
{
    private readonly ICalendarClient _calendarClient;
    private readonly ISentReminderRepository _sentReminders;
    private readonly IReminderTextComposer _composer;
    private readonly ISlackClient _slack;
    private readonly ISlackConfiguration _slackConfiguration;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SendAnnouncements> _logger;
    private readonly AnnounceUpcomingEventsService _dueSlice = new();

    public SendAnnouncements(
        ICalendarClient calendarClient,
        ISentReminderRepository sentReminders,
        IReminderTextComposer composer,
        ISlackClient slack,
        ISlackConfiguration slackConfiguration,
        TimeProvider timeProvider,
        ILogger<SendAnnouncements> logger)
    {
        _calendarClient = calendarClient;
        _sentReminders = sentReminders;
        _composer = composer;
        _slack = slack;
        _slackConfiguration = slackConfiguration;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task ExecuteAsync(
        string calendarId,
        int previewDays,
        string timeZone,
        CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var events = await _calendarClient.ListUpcomingEventsAsync(
            calendarId,
            now,
            now.AddDays(previewDays),
            timeZone,
            cancellationToken);
        if (events.Count == 0)
        {
            return;
        }

        var eventIds = events.Select(calendarEvent => calendarEvent.Id).ToList();
        var history = (await _sentReminders.GetRemindersForEventsAsync(eventIds, cancellationToken))
            .Select(ToHistory)
            .ToList();

        var due = _dueSlice.Execute(new AnnounceUpcomingEventsRequest(events, now, history))
            .RemindersToSend;

        foreach (var reminder in due)
        {
            await SendReminderAsync(events, reminder, now, cancellationToken);
        }
    }

    private async Task SendReminderAsync(
        IReadOnlyList<CalendarEvent> events,
        Reminder reminder,
        DateTimeOffset createdUtc,
        CancellationToken cancellationToken)
    {
        var @event = events.First(calendarEvent => calendarEvent.Id == reminder.EventId);

        if (!await SaveAsPending(reminder, createdUtc, cancellationToken))
        {
            _logger.LogInformation(
                "Reminder {ReminderType} for event {EventId} is already recorded; skipping.",
                reminder.Type,
                reminder.EventId);
            return;
        }

        var text = await _composer.ComposeAsync(ReminderFacts.Create(@event, reminder.Type), cancellationToken);

        // A reminder is calendar data: it stays plain text, so it can create no links or
        // mentions (SLK-013)
        var part = new SlackMessagePart
        {
            Text = text,
            Segments = [new SlackMessageSegment { Kind = SlackMessageSegmentKind.PlainText, Content = text }]
        };

        try
        {
            await _slack.SendMessageAsync(_slackConfiguration.AppointedChannelId, part, cancellationToken: cancellationToken);
        }
        catch (SlackSendFailedException)
        {
            // ANN-010: Slack answered that the message was not sent, so it is safe to
            // drop the Pending row and let the next poll detect and send it again.
            await _sentReminders.RemovePendingReminderAsync(reminder.EventId, reminder.StartAsText, reminder.Type, cancellationToken);
            _logger.LogWarning(
                "Slack could not deliver reminder {ReminderType} for event {EventId}; it will be sent again after the next poll.",
                reminder.Type,
                reminder.EventId);
            return;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // ANN-010: the outcome is unknown — the message may have been delivered — so
            // the Pending row stays and the reminder is never resent; continue the cycle.
            _logger.LogWarning(
                ex,
                "Sending reminder {ReminderType} for event {EventId} failed with an unknown outcome; it stays Pending.",
                reminder.Type,
                reminder.EventId);
            return;
        }

        await _sentReminders.MarkAsSentAsync(reminder.EventId, reminder.StartAsText, reminder.Type, cancellationToken);
        _logger.LogInformation("Sent reminder {ReminderType} for event {EventId}.", reminder.Type, reminder.EventId);
    }

    private async Task<bool> SaveAsPending(Reminder reminder, DateTimeOffset createdUtc, CancellationToken cancellationToken)
    {
        return await _sentReminders.SavePendingReminderAsync(
            new SentReminder
            {
                EventId = reminder.EventId,
                EventName = reminder.EventName, // ANN-014
                StartAsText = reminder.StartAsText,
                Type = reminder.Type,
                Status = SentReminderStatus.Pending,
                CreatedAtUtc = createdUtc
            },
            cancellationToken);
    }

    private static SentReminderDto ToHistory(SentReminder reminder)
    {
        // A Pending row has no send time yet; its creation time stands in so the due
        // slice can treat it as recently handled. Its event, start text and type already
        // block the same reminder from being picked up again (ANN-009).
        return new SentReminderDto(
            reminder.EventId,
            reminder.EventName,
            reminder.StartAsText,
            reminder.Type,
            reminder.SentAtUtc ?? reminder.CreatedAtUtc);
    }
}
