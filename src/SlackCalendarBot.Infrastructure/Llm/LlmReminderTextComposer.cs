using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;
using SlackCalendarBot.Infrastructure.Configuration;

namespace SlackCalendarBot.Infrastructure.Llm;

/// <summary>
/// Composes the Swedish reminder text (ANN-013) with the configured LLM, which fetches the stored
/// facts through the <c>get_event_facts</c> tool and is instructed to use only those (ANN-006).
/// Text that fails validation, an empty answer, a timeout or any failure always fall back to the
/// standard template. A composition never throws, because the reminder must always be sent.
/// </summary>
public sealed class LlmReminderTextComposer : IReminderTextComposer
{
    private const string GetEventFactsTool = "get_event_facts";
    private const string Prompt = "Skriv påminnelsen.";

    private readonly IChatClient _chatClient;
    private readonly LlmOptions _options;
    private readonly ILogger<LlmReminderTextComposer> _logger;

    public LlmReminderTextComposer(
        IChatClient chatClient,
        IOptions<LlmOptions> options,
        ILogger<LlmReminderTextComposer> logger)
    {
        _chatClient = chatClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string> ComposeAsync(ReminderFacts facts, CancellationToken cancellationToken)
    {
        using var timeoutSource = new CancellationTokenSource(_options.Timeout);
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        try
        {
            var agent = CreateAgent(facts);
            var response = await agent.RunAsync(Prompt, null, null, linkedSource.Token);
            return AcceptableTextOrTemplate(facts, response.Text);
        }
        catch (Exception ex)
        {
            // A failed LLM call must never block the delivery of the reminder.
            _logger.LogWarning(ex, "Could not compose reminder text for {ReminderType} event '{Title}'; sending standard template.", facts.Type, facts.Title);
            return ReminderTemplateBuilder.Build(facts);
        }
    }

    private ChatClientAgent CreateAgent(ReminderFacts facts)
    {
        var getEventFacts = AIFunctionFactory.Create(
            () => facts,
            GetEventFactsTool,
            "Hämtar de lagrade fakta om händelsen: titel, dag och datum, tid och plats om några finns.",
            null);

        return _chatClient.AsAIAgent(
            Instructions(),
            "ReminderTextWriter",
            "Sätter upp kort påminnelsetext på svenska för en kalenderhändelse.",
            [getEventFacts],
            null,
            null);
    }

    private string Instructions()
    {
        return $"""
            Du skriver korta påminnelser på svenska.
            Hämta först händelsens fakta med verktyget {GetEventFactsTool} och använd uteslutande dessa fakta — ingen egen kunskap eller gissningar.
            Texten ska innehålla exakt händelsens titel, dag och datum (t.ex. onsdag 14 maj) samt, om de finns i fakta, tid och plats.
            Håll texten till högst {_options.MaxCharacters} tecken.
            Svara med påminnelsetexten ensam, utan förklaringar.
            """;
    }

    private string AcceptableTextOrTemplate(ReminderFacts facts, string? text)
    {
        if (text is { Length: > 0 } acceptableText &&
            ReminderTextValidator.IsAcceptable(facts, acceptableText, _options.MaxCharacters))
        {
            return acceptableText;
        }

        _logger.LogWarning("LLM text for {ReminderType} event '{Title}' failed validation; sending standard template.", facts.Type, facts.Title);
        return ReminderTemplateBuilder.Build(facts);
    }
}
