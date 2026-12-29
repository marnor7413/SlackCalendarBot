using Microsoft.Extensions.Logging;
using SlackCalendarBot.Application.Abstractions;

namespace SlackCalendarBot.Application.Features.HandleSlackMessage;

public sealed class HandleSlackMessageUseCase
{
    private readonly IMessageIdempotencyService _idempotencyService;
    private readonly ISlackConfiguration _slackConfig;
    private readonly ILogger<HandleSlackMessageUseCase> _logger;

    private const string BaseReplyText = "Hej! Jag är inte riktigt klar än, men snart kan jag hjälpa till med föreningens kalender.";
    private const string ThreadNoteText = "Vill du skriva mer? Börja med @kalenderbert eller skriv till mig privat.";

    public HandleSlackMessageUseCase(IMessageIdempotencyService idempotencyService, ISlackConfiguration slackConfig, ILogger<HandleSlackMessageUseCase> logger)
    {
        _idempotencyService = idempotencyService;
        _slackConfig = slackConfig;
        _logger = logger;
    }

    public HandleSlackMessageResponse Execute(HandleSlackMessageRequest request)
    {
        _logger.LogInformation("HandleSlackMessageUseCase: Processing message {MessageId} from {User} in {Channel}", 
            request.MessageId, request.SenderId, request.ChannelId);

        // SLK-005: Never answer bots or itself
        if (request.IsBot)
        {
            _logger.LogInformation("HandleSlackMessageUseCase: Ignoring message {MessageId} because sender is a bot", request.MessageId);
            return new HandleSlackMessageResponse(false);
        }

        // SLK-004: One answer per message
        if (_idempotencyService.HasBeenProcessed(request.MessageId))
        {
            _logger.LogInformation("HandleSlackMessageUseCase: Ignoring message {MessageId} because it was already processed", request.MessageId);
            return new HandleSlackMessageResponse(false);
        }

        // SLK-001: Only appointed channel and private messages
        bool isAppointedChannel = request.ChannelId == _slackConfig.AppointedChannelId;
        bool isPrivateMessage = request.IsPrivateMessage;

        if (!isAppointedChannel && !isPrivateMessage)
        {
            _logger.LogInformation("HandleSlackMessageUseCase: Ignoring message {MessageId} because it is not in the appointed channel {AppointedChannel} and is not a private message", 
                request.MessageId, _slackConfig.AppointedChannelId);
            return new HandleSlackMessageResponse(false);
        }

        // SLK-002: In channel, only when mentioned
        if (isAppointedChannel && !request.IsMention)
        {
            _logger.LogInformation("HandleSlackMessageUseCase: Ignoring message {MessageId} in appointed channel {AppointedChannel} because it is not a mention", 
                request.MessageId, _slackConfig.AppointedChannelId);
            return new HandleSlackMessageResponse(false);
        }

        // Mark as processed now that we've decided to reply
        _idempotencyService.MarkAsProcessed(request.MessageId);

        if (isPrivateMessage)
        {
            _logger.LogInformation("HandleSlackMessageUseCase: Decided to reply to private message {MessageId}", request.MessageId);
            return new HandleSlackMessageResponse(true, BaseReplyText, false);
        }

        // It's the appointed channel and a mention
        string text = $"{BaseReplyText}\n{ThreadNoteText}";
        
        _logger.LogInformation("HandleSlackMessageUseCase: Decided to reply to mention {MessageId} in appointed channel {AppointedChannel}", 
            request.MessageId, _slackConfig.AppointedChannelId);

        // SLK-003: Answers are written in a thread
        // We reply in thread if it's a mention. If it's already in a thread, 
        // the Infrastructure layer will use the ThreadId from the request.
        return new HandleSlackMessageResponse(true, text, true);
    }
}
