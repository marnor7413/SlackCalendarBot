using Microsoft.Extensions.Logging;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.ComposeConversationAnswer;
using SlackCalendarBot.Application.Messages;
using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Application.Features.HandleSlackMessage;

/// <summary>
/// Answers a member's question about upcoming events (CAL-005). The decision to reply, and where, is
/// made by the code (SLK-001…SLK-005); the answer text is the composer's, sent unchanged (LLM-001,
/// LLM-009); every date and the events themselves come from the calendar, never from the LLM (LLM-007);
/// and every reply the code itself writes is Swedish (LLM-011). An answer that is not ready within
/// three seconds gets a short notice first, which is replaced by the answer (SLK-009).
/// </summary>
public sealed class HandleSlackMessageUseCase
{
    private readonly IMessageIdempotencyService _idempotencyService;
    private readonly ISlackConfiguration _slackConfig;
    private readonly ISlackClient _slackClient;
    private readonly ICalendarConfiguration _calendarConfig;
    private readonly ICalendarClient _calendarClient;
    private readonly IConversationAnswerComposer _answerComposer;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<HandleSlackMessageUseCase> _logger;

    /// <summary>
    /// The short note that ends every answer in a channel, telling the member how to ask more
    /// (SLK-010).
    /// </summary>
    private const string ThreadNoteText = "Vill du skriva mer? Börja med @kalenderbert eller skriv till mig privat.";

    /// <summary>
    /// The short, plain reply when the calendar cannot be read: asks the member to try again in a
    /// little while, never a technical error (SLK-011, SLK-007).
    /// </summary>
    private const string CalendarUnavailableText = "Jag är ledsen, jag kan inte läsa kalendern just nu. Försök gärna igen om en liten stund.";

    /// <summary>
    /// The notice posted when the answer is not ready within the window (SLK-009). It is written by
    /// the code and is therefore Swedish (LLM-011): the LLM has not answered yet, so the member's
    /// language cannot be applied to it.
    /// </summary>
    private const string SlowAnswerNoticeText = "Ett ögonblick, jag kollar...";

    /// <summary>
    /// The notice sent when an answer, or part of it, could not be delivered, or the outcome is
    /// unclear. Always Swedish, regardless of LLM-001: it is written by the code (SLK-014).
    /// </summary>
    private const string AnswerFailureNoticeText = "Något gick fel när jag skulle svara, så hela svaret kanske inte kom fram. Ställ gärna frågan igen.";

    /// <summary>
    /// The time after which the answer is considered slow and the notice is posted (SLK-009).
    /// </summary>
    private static readonly TimeSpan SlowAnswerWindow = TimeSpan.FromSeconds(3);

    public HandleSlackMessageUseCase(
        IMessageIdempotencyService idempotencyService,
        ISlackConfiguration slackConfig,
        ISlackClient slackClient,
        ICalendarConfiguration calendarConfig,
        ICalendarClient calendarClient,
        IConversationAnswerComposer answerComposer,
        TimeProvider timeProvider,
        ILogger<HandleSlackMessageUseCase> logger)
    {
        _idempotencyService = idempotencyService;
        _slackConfig = slackConfig;
        _slackClient = slackClient;
        _calendarConfig = calendarConfig;
        _calendarClient = calendarClient;
        _answerComposer = answerComposer;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Decides whether to reply to a Slack message, and if so, what to reply. Never throws to the
    /// caller: when the calendar cannot be read the member gets a short plain reply (SLK-011, SLK-007).
    /// </summary>
    public async Task<HandleSlackMessageResponse> ExecuteAsync(HandleSlackMessageRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Handling message {MessageId} from {User} in {Channel}",
            request.MessageId, request.SenderId, request.ChannelId);

        // SLK-005: Never answer bots or itself
        if (request.IsBot)
        {
            _logger.LogInformation("Ignoring message {MessageId} because the sender is a bot", request.MessageId);
            return new HandleSlackMessageResponse(false);
        }

        // SLK-004: One answer per message
        if (_idempotencyService.HasBeenProcessed(request.MessageId))
        {
            _logger.LogInformation("Ignoring message {MessageId} because it was already processed", request.MessageId);
            return new HandleSlackMessageResponse(false);
        }

        // SLK-001: Only the appointed channel and private messages
        if (!request.IsPrivateMessage && request.ChannelId != _slackConfig.AppointedChannelId)
        {
            _logger.LogInformation(
                "Ignoring message {MessageId} because it is not in the appointed channel {AppointedChannel} and is not a private message",
                request.MessageId, _slackConfig.AppointedChannelId);
            return new HandleSlackMessageResponse(false);
        }

        // SLK-002: In a channel, only when mentioned
        if (!request.IsPrivateMessage && !request.IsMention)
        {
            _logger.LogInformation(
                "Ignoring message {MessageId} in the appointed channel {AppointedChannel} because it is not a mention",
                request.MessageId, _slackConfig.AppointedChannelId);
            return new HandleSlackMessageResponse(false);
        }

        // SLK-004: We have decided to reply, so mark the message as processed
        _idempotencyService.MarkAsProcessed(request.MessageId);

        string answer;
        if (string.IsNullOrWhiteSpace(request.Text))
        {
            // SLK-008: A blank message gets the fixed not-understood reply; the code sends the Swedish
            // text (LLM-011) and the LLM is not involved at all
            answer = NotUnderstoodReply.Swedish;
        }
        else
        {
            // SLK-009: An answer is not expected to take more than a few seconds. If it is not
            // ready when the window is over, post a short notice first and replace it with the
            // answer once it arrives.
            var answerTask = ComposeAnswerAsync(request, cancellationToken);

            if (await AnswerNotReadyAfterWindowAsync(answerTask))
            {
                return await ReplaceNoticeWithAnswerAsync(request, answerTask, cancellationToken);
            }

            answer = await answerTask;
        }

        _logger.LogInformation("Replying to message {MessageId} in {Channel}", request.MessageId, request.ChannelId);

        try
        {
            await SendAnswerAsync(request, answer, cancellationToken);
        }
        catch (Exception ex)
        {
            // SLK-014: the first part did not — or may not have — reached Slack; the member gets one
            // fixed failure notice, the answer is never re-sent, and the failure never escapes (LOG-001)
            _logger.LogWarning(ex, "Could not send the answer for message {MessageId}", request.MessageId);
            await SendAnswerFailureNoticeAsync(request, cancellationToken);
            return new HandleSlackMessageResponse(false, HandlerMustNotSend: true);
        }

        // The answer is already in Slack, so the handler must not send it again (SLK-004).
        var text = BuildAnswerText(request.IsPrivateMessage, answer);
        return request.IsPrivateMessage
            ? new HandleSlackMessageResponse(true, text, false, HandlerMustNotSend: true)
            : new HandleSlackMessageResponse(true, text, true, HandlerMustNotSend: true);
    }

    /// <summary>
    /// True when the window for a quick answer has passed before the answer was ready (SLK-009).
    /// </summary>
    private async Task<bool> AnswerNotReadyAfterWindowAsync(Task<string> answerTask)
    {
        if (answerTask.IsCompletedSuccessfully)
        {
            return false;
        }

        var window = ExpiredWindowAsync();
        var firstFinished = await Task.WhenAny(answerTask, window);
        return firstFinished != answerTask;
    }

    /// <summary>
    /// Completes when the slow-answer window has elapsed on the injected clock (SLK-009).
    /// </summary>
    private Task ExpiredWindowAsync()
    {
        var expired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _timeProvider.CreateTimer(_ => expired.TrySetResult(), null, SlowAnswerWindow, TimeSpan.Zero);
        return expired.Task;
    }

    /// <summary>
    /// SLK-009: Posts the short notice in place of the still-missing answer, then replaces the
    /// notice with the answer once it arrives, so the notice never stays the last word. A reply
    /// that is already in Slack is never sent again by the caller (SLK-004).
    /// </summary>
    private async Task<HandleSlackMessageResponse> ReplaceNoticeWithAnswerAsync(
        HandleSlackMessageRequest request,
        Task<string> answerTask,
        CancellationToken cancellationToken)
    {
        // In a channel the notice stays in the thread of the question (SLK-003); in a DM it is
        // never posted in a thread, even if the message carried a thread (SLK-009).
        string? noticeThreadId = request.IsPrivateMessage ? null : request.ThreadId;

        string noticeTs;
        try
        {
            _logger.LogInformation("The answer to message {MessageId} is taking longer than expected; posting the notice", request.MessageId);
            // A notice is written by the code, so it stays plain text (LLM-011)
            noticeTs = await _slackClient.SendMessageAsync(request.ChannelId, ToPart(SlowAnswerNoticeText, SlackMessageSegmentKind.PlainText), noticeThreadId, cancellationToken);
        }
        catch (Exception ex)
        {
            // The notice could not be sent. The member still has to get the answer: wait for it
            // and send it ourselves in the normal place (SLK-009); the failure is logged
            // (LOG-001), never retried here
            _logger.LogWarning(
                ex,
                "Could not post the slow-answer notice for message {MessageId}; the answer will be sent as a new message",
                request.MessageId);
            var answerText = await answerTask;
            await SendAnswerAsync(request, answerText, cancellationToken);

            // The answer is already in Slack, so the handler must not send it again (SLK-004).
            var text = BuildAnswerText(request.IsPrivateMessage, answerText);
            return request.IsPrivateMessage
                ? new HandleSlackMessageResponse(true, text, false, HandlerMustNotSend: true)
                : new HandleSlackMessageResponse(true, text, true, HandlerMustNotSend: true);
        }

        // SLK-009: wait for the answer, whatever it takes; the notice is its placeholder
        var answer = await answerTask;

        // The replacement is exactly what the member would have received in the fast path, so the
        // notice is never left standing as an incomplete reply (SLK-009); the answer is the
        // composer's text and renders as Markdown (LLM-014). The first part replaces the notice
        // and any further part follows in the question's thread (SLK-003)
        var parts = SlackMessageFormatter.BuildAnswer(answer, !request.IsPrivateMessage); // SLK-010, SLK-012

        try
        {
            await _slackClient.UpdateMessageAsync(request.ChannelId, noticeTs, parts[0], cancellationToken);
            _logger.LogInformation("Replaced the slow-answer notice with the answer for message {MessageId}", request.MessageId);
        }
        catch (SlackUpdateFailedException ex)
        {
            // ANN-010: Slack answered that the update definitely did not happen, so every part is
            // safe to send exactly once, in the same place it would normally go
            _logger.LogWarning(
                ex,
                "Replacing the slow-answer notice failed for message {MessageId}; sending the answer as a new message",
                request.MessageId);

            try
            {
                await _slackClient.SendMessageAsync(request.ChannelId, parts[0], noticeThreadId, cancellationToken);
            }
            catch (Exception sendEx)
            {
                // The answer is not in Slack (ANN-010), so the member gets one failure notice (SLK-014)
                _logger.LogWarning(
                    sendEx,
                    "Could not send the answer as a new message for {MessageId}",
                    request.MessageId);
                await SendAnswerFailureNoticeAsync(request, cancellationToken);
                return new HandleSlackMessageResponse(false, HandlerMustNotSend: true);
            }
        }
        catch (Exception ex)
        {
            // ANN-010: it is unknown whether the update was applied; resending could write the
            // answer twice, so no part may be sent again (SLK-004)
            _logger.LogWarning(
                ex,
                "Replacing the slow-answer notice has an unknown outcome for message {MessageId}; not re-sending the answer",
                request.MessageId);
            await SendAnswerFailureNoticeAsync(request, cancellationToken);
            return new HandleSlackMessageResponse(false, HandlerMustNotSend: true);
        }

        // SLK-004: the first part is already in Slack, so each later part is attempted once, and
        // at most once; a failure is logged as a single warning and never retried
        await SendRemainingPartsAsync(request, parts, noticeThreadId, cancellationToken);

        // The answer is already in Slack, so the caller must not send it again (SLK-004)
        return new HandleSlackMessageResponse(false, HandlerMustNotSend: true);
    }

    private async Task<string> ComposeAnswerAsync(HandleSlackMessageRequest request, CancellationToken cancellationToken)
    {
        var nowUtc = _timeProvider.GetUtcNow();

        IReadOnlyList<CalendarEvent> events;
        try
        {
            // CAL-005: From now to now plus the configured number of days, in the calendar's time
            // zone; the server time zone is never used
            events = await _calendarClient.ListUpcomingEventsAsync(
                _calendarConfig.CalendarId,
                nowUtc,
                nowUtc.AddDays(_calendarConfig.DaysAhead),
                _calendarConfig.TimeZone,
                cancellationToken);
        }
        catch (Exception ex)
        {
            // SLK-011 (SLK-007): A short plain reply asking the member to try again in a little
            // while; the failure is recorded in the log (LOG-001) and no technical error is shown
            _logger.LogWarning(
                ex,
                "Could not read calendar {CalendarId}; replying with the calendar-unavailable text (message {MessageId})",
                _calendarConfig.CalendarId,
                request.MessageId);
            return CalendarUnavailableText;
        }

        // LLM-005: "Today" is the date in the calendar's time zone, decided by the code
        var todayInCalendarZone = TodayInCalendarZone(nowUtc);
        var facts = ConversationFacts.Create(request.Text, todayInCalendarZone, events);
        return await _answerComposer.ComposeAsync(facts, cancellationToken);
    }

    /// <summary>
    /// Sends the answer part by part, in order (SLK-012). In a channel the parts go to the
    /// question's thread (SLK-003); in a private message they never post in a thread, even if
    /// the request carried one. A failure to send the first part propagates to the caller, which
    /// then tells the member the answer did not arrive (SLK-014); a failure of a later part is
    /// logged as a single warning and never retried (SLK-004).
    /// </summary>
    private async Task SendAnswerAsync(HandleSlackMessageRequest request, string answer, CancellationToken cancellationToken)
    {
        string? threadId = request.IsPrivateMessage ? null : request.ThreadId;
        var parts = SlackMessageFormatter.BuildAnswer(answer, !request.IsPrivateMessage); // SLK-010
        await _slackClient.SendMessageAsync(request.ChannelId, parts[0], threadId, cancellationToken);
        await SendRemainingPartsAsync(request, parts, threadId, cancellationToken);
    }

    /// <summary>
    /// Sends every answer part after the first, in order (SLK-012), in <paramref name="threadId"/>.
    /// An earlier part is already visible to the member, so a failure is never retried: it is
    /// logged once as a warning carrying the message id (SLK-004, LOG-001), the member gets one
    /// failure notice (SLK-014), and nothing propagates.
    /// </summary>
    private async Task SendRemainingPartsAsync(
        HandleSlackMessageRequest request,
        IReadOnlyList<SlackMessagePart> parts,
        string? threadId,
        CancellationToken cancellationToken)
    {
        try
        {
            foreach (var part in parts.Skip(1))
            {
                await _slackClient.SendMessageAsync(request.ChannelId, part, threadId, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Could not send a later part of the answer for message {MessageId}",
                request.MessageId);
            await SendAnswerFailureNoticeAsync(request, cancellationToken);
        }
    }

    /// <summary>
    /// Tells the member that the answer could not be delivered, or its outcome is unclear (SLK-014):
    /// one fixed notice, in the conversation of the question — the thread in a channel (SLK-003),
    /// never in a thread in a private conversation (SLK-009) — sent at most once, as plain text.
    /// If the notice itself cannot be sent, the failure is only logged (LOG-001); it is never
    /// retried and never escapes.
    /// </summary>
    private async Task SendAnswerFailureNoticeAsync(HandleSlackMessageRequest request, CancellationToken cancellationToken)
    {
        string? threadId = request.IsPrivateMessage ? null : request.ThreadId;
        // The notice is written by the code, so it stays plain text (LLM-011)
        var notice = ToPart(AnswerFailureNoticeText, SlackMessageSegmentKind.PlainText);

        try
        {
            await _slackClient.SendMessageAsync(request.ChannelId, notice, threadId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Could not send the answer failure notice for message {MessageId}",
                request.MessageId);
        }
    }

    /// <summary>
    /// SLK-010: only a channel answer ends with the note on how to continue; a private answer is
    /// the plain answer text.
    /// </summary>
    private static string BuildAnswerText(bool isPrivateMessage, string answer)
        => isPrivateMessage ? answer : $"{answer}\n{ThreadNoteText}";

    /// <summary>
    /// Wraps one composed text as a single-segment part: the text is the display content and
    /// the message's text alike (SLK-012).
    /// </summary>
    private static SlackMessagePart ToPart(string text, SlackMessageSegmentKind kind)
        => new()
        {
            Text = text,
            Segments = [new SlackMessageSegment { Kind = kind, Content = text }]
        };

    private DateOnly TodayInCalendarZone(DateTimeOffset nowUtc)
    {
        var calendarZone = TimeZoneInfo.FindSystemTimeZoneById(_calendarConfig.TimeZone);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(nowUtc.UtcDateTime, calendarZone);
        return DateOnly.FromDateTime(localNow.Date);
    }
}
