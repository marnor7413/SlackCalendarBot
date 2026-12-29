using SlackCalendarBot.Application.Abstractions;

namespace SlackCalendarBot.Application.Features.HandleSlackMessage;

public sealed class HandleSlackMessageUseCase
{
    private readonly IMessageIdempotencyService _idempotencyService;
    private readonly ISlackConfiguration _slackConfig;

    private const string BaseReplyText = "Hej! Jag är inte riktigt klar än, men snart kan jag hjälpa till med föreningens kalender.";
    private const string ThreadNoteText = "Vill du skriva mer? Börja med @kalenderbert eller skriv till mig privat.";

    public HandleSlackMessageUseCase(IMessageIdempotencyService idempotencyService, ISlackConfiguration slackConfig)
    {
        _idempotencyService = idempotencyService;
        _slackConfig = slackConfig;
    }

    public HandleSlackMessageResponse Execute(HandleSlackMessageRequest request)
    {
        // SLK-005: Never answer bots or itself
        if (request.IsBot)
        {
            return new HandleSlackMessageResponse(false);
        }

        // SLK-004: One answer per message
        if (_idempotencyService.HasBeenProcessed(request.MessageId))
        {
            return new HandleSlackMessageResponse(false);
        }

        // SLK-001: Only appointed channel and private messages
        bool isAppointedChannel = request.ChannelId == _slackConfig.AppointedChannelId;
        bool isPrivateMessage = request.IsPrivateMessage;

        if (!isAppointedChannel && !isPrivateMessage)
        {
            return new HandleSlackMessageResponse(false);
        }

        // SLK-002: In channel, only when mentioned
        if (isAppointedChannel && !request.IsMention)
        {
            return new HandleSlackMessageResponse(false);
        }

        // Mark as processed now that we've decided to reply
        _idempotencyService.MarkAsProcessed(request.MessageId);

        if (isPrivateMessage)
        {
            return new HandleSlackMessageResponse(true, BaseReplyText, false);
        }

        // It's the appointed channel and a mention
        string text = $"{BaseReplyText}\n{ThreadNoteText}";

        // SLK-003: Answers are written in a thread
        // We reply in thread if it's a mention. If it's already in a thread, 
        // the Infrastructure layer will use the ThreadId from the request.
        return new HandleSlackMessageResponse(true, text, true);
    }
}
