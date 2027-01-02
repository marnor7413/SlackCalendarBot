using Microsoft.Extensions.Logging;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.ComposeConversationAnswer;
using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Application.Features.HandleSlackMessage;

/// <summary>
/// Answers a member's question about upcoming events (CAL-005). The decision to reply, and where, is
/// made by the code (SLK-001…SLK-005); the answer text is the composer's, sent unchanged (LLM-001,
/// LLM-009); every date and the events themselves come from the calendar, never from the LLM (LLM-007);
/// and every reply the code itself writes is Swedish (LLM-011). An answer that is not ready within
/// three seconds gets a short notice first, which is replaced by the answer (SLK-009). The gates and
/// the composition stay here; once the answer task is created, sending it is <see cref="SendSlackAnswer"/>.
/// </summary>
public sealed class HandleSlackMessageUseCase
{
    private readonly IMessageIdempotencyService _idempotencyService;
    private readonly ISlackConfiguration _slackConfig;
    private readonly ICalendarConfiguration _calendarConfig;
    private readonly ICalendarClient _calendarClient;
    private readonly IConversationAnswerComposer _answerComposer;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<HandleSlackMessageUseCase> _logger;
    private readonly SendSlackAnswer _sender;

    /// <summary>
    /// The short, plain reply when the calendar cannot be read: asks the member to try again in a
    /// little while, never a technical error (SLK-011, SLK-007).
    /// </summary>
    private const string CalendarUnavailableText = "Jag är ledsen, jag kan inte läsa kalendern just nu. Försök gärna igen om en liten stund.";

    public HandleSlackMessageUseCase(
        IMessageIdempotencyService idempotencyService,
        ISlackConfiguration slackConfig,
        ICalendarConfiguration calendarConfig,
        ICalendarClient calendarClient,
        IConversationAnswerComposer answerComposer,
        TimeProvider timeProvider,
        ILogger<HandleSlackMessageUseCase> logger,
        SendSlackAnswer sender)
    {
        _idempotencyService = idempotencyService;
        _slackConfig = slackConfig;
        _calendarConfig = calendarConfig;
        _calendarClient = calendarClient;
        _answerComposer = answerComposer;
        _timeProvider = timeProvider;
        _logger = logger;
        _sender = sender;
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

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            // SLK-008: A blank message gets the fixed not-understood reply; the code sends the Swedish
            // text (LLM-011) and the LLM is not involved at all
            return await _sender.SendAnswerAsync(request, Task.FromResult(NotUnderstoodReply.Swedish), cancellationToken);
        }

        // SLK-009: An answer is not expected to take more than a few seconds. If it is not
        // ready when the window is over, post a short notice first and replace it with the
        // answer once it arrives.
        var answerTask = ComposeAnswerAsync(request, cancellationToken);
        return await _sender.SendAnswerAsync(request, answerTask, cancellationToken);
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

    private DateOnly TodayInCalendarZone(DateTimeOffset nowUtc)
    {
        var calendarZone = TimeZoneInfo.FindSystemTimeZoneById(_calendarConfig.TimeZone);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(nowUtc.UtcDateTime, calendarZone);
        return DateOnly.FromDateTime(localNow.Date);
    }
}
