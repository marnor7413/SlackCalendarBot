using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Features.ComposeConversationAnswer;
using SlackCalendarBot.Infrastructure.Configuration;

namespace SlackCalendarBot.Infrastructure.Llm;

/// <summary>
/// Composes the answer to a member's question about upcoming events (CAL-005) with the configured LLM
/// (LLM-004). The facts are given to the LLM in its instructions and are its only material (LLM-007);
/// every date, time and number calculation goes through the <see cref="DateMathTool"/> (LLM-005) and the
/// <see cref="CalculatorTool"/> (LLM-006, LLM-008), never the LLM itself. The answer is in the member's
/// language (LLM-001), short and plain (LLM-010). A detail question about an event is answered directly, naming
/// the event and its stored description, or saying it has none (LLM-013). An out-of-purpose question gets the fixed, owner-approved
/// purpose-keeping reply (LLM-009); until the creation slice exists, creating, changing or deleting an event
/// is out of purpose too (LLM-012). An empty answer, text that fails validation, a timeout or any failure
/// always fall back to the Swedish template (LLM-011). A composition never throws, because the member's
/// question is always answered.
/// </summary>
public sealed class LlmConversationAnswerComposer : IConversationAnswerComposer
{
    private readonly IChatClient _chatClient;
    private readonly LlmOptions _options;
    private readonly DateMathTool _dateMath;
    private readonly ILogger<LlmConversationAnswerComposer> _logger;

    public LlmConversationAnswerComposer(
        IChatClient chatClient,
        IOptions<LlmOptions> options,
        DateMathTool dateMath,
        ILogger<LlmConversationAnswerComposer> logger)
    {
        _chatClient = chatClient;
        _options = options.Value;
        _dateMath = dateMath;
        _logger = logger;
    }

    public async Task<string> ComposeAsync(ConversationFacts facts, CancellationToken cancellationToken)
    {
        using var timeoutSource = new CancellationTokenSource(_options.Timeout);
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        try
        {
            var agent = CreateAgent(facts);
            var response = await agent.RunAsync(facts.MemberMessage, null, null, linkedSource.Token);
            return AcceptableTextOrTemplate(facts, response.Text);
        }
        catch (Exception ex)
        {
            // A failed LLM call must never leave the member's question unanswered.
            _logger.LogWarning(ex, "Could not compose a conversation answer to a message of {Length} characters; sending standard template.", facts.MemberMessage.Length);
            return ConversationTemplateBuilder.Build(facts);
        }
    }

    private ChatClientAgent CreateAgent(ConversationFacts facts)
    {
        AIFunction[] tools =
        [
            AIFunctionFactory.Create(_dateMath.DaysBetween, "days_between", "Antal dagar mellan två datum (yyyy-MM-dd). Negativt tal om fromDate är senare än toDate.", null),
            AIFunctionFactory.Create(_dateMath.AddDays, "add_days", "Lägger till dagar till ett datum (yyyy-MM-dd); negativt tal drar bort dagar.", null),
            AIFunctionFactory.Create(_dateMath.AddWeeks, "add_weeks", "Lägger till hela veckor till ett datum (yyyy-MM-dd); negativt tal drar bort veckor.", null),
            AIFunctionFactory.Create(_dateMath.AddMonths, "add_months", "Lägger till hela månader till ett datum (yyyy-MM-dd); negativt tal drar bort månader.", null),
            AIFunctionFactory.Create(_dateMath.Weekday, "weekday", "Veckodagen för ett datum (yyyy-MM-dd).", null),
            AIFunctionFactory.Create(_dateMath.AddTime, "add_time", "Lägger till timmar och minuter till ett datum och en tid (yyyy-MM-ddTHH:mm).", null),
            AIFunctionFactory.Create(_dateMath.TimeBetween, "time_between", "Tiden mellan två tidpunkter (yyyy-MM-ddTHH:mm) som en ISO 8601-tidsrymd.", null),
            AIFunctionFactory.Create(CalculatorTool.Evaluate, "calculator", "Räknar uttryck med tal, parenteser, +, -, *, / och procent, med korrekt decimalaritet.", null)
        ];

        return _chatClient.AsAIAgent(
            Instructions(facts),
            "ConversationAnswerComposer",
            "Svarar på frågor om föreningens kommande händelser, kort och i klartal.",
            tools,
            null,
            null);
    }

    private string Instructions(ConversationFacts facts)
    {
        return $"""
            Du svarar på en fråga om föreningens kommande händelser. Svar kort och i klartal, utan tekniska termer.
            Svara på samma språk som frågan: fråga på svenska ger svar på svenska, fråga på annat språk ger svar på engelska.
            Använd uteslutande de fakta från kalendern nedan — ingen egen kunskap och inga gissningar. Vet du inte, så säg det.
            Räkna aldrig själv: alla beräkningar av dagar, veckor, månader, veckodagar och tider gör du med verktygen.
            Beräkningar på datum och tid går alltid till datum- och tidsverktygen. Kalkylatortyget används enbart för räkneoperationer kopplade till en händelse.
            Om frågan handlar om detaljer kring en händelse, som dess beskrivning, svara direkt på just den frågan: namnge händelsen och ange dess beskrivning, eller säg att händelsen inte har beskrivning — istället för att bara upprepa händelselistan.
            Håll svaret till högst {_options.MaxCharacters} tecken.
            Du kan inte skapa, ändra eller ta bort händelser, till exempel i en begäran som 'Kan du skapa en ny händelse?'. En sådan begäran är utanför botens syfte.
            Om frågan handlar om något annat än föreningens händelser, eller om en begäran att skapa, ändra eller ta bort en händelse, svara med exakt OUT_OF_PURPOSE:SWEDISH om frågan är på svenska, annars med exakt OUT_OF_PURPOSE:ENGLISH — utan någon annan text.
            Om du inte förstod frågan, svara med exakt NOT_UNDERSTOOD:SWEDISH om frågan är på svenska, annars med exakt NOT_UNDERSTOOD:ENGLISH — utan någon annan text.

            Idag är {facts.TodayIsoDate}.
            {EventLines(facts)}
            """;
    }

    private static string EventLines(ConversationFacts facts)
    {
        if (facts.Events.Count == 0)
        {
            return "Det finns inga kommande händelser.";
        }

        var lines = new List<string>(facts.Events.Count);
        foreach (var @event in facts.Events)
        {
            lines.Add(EventLine(@event));
        }

        return "Kommande händelser:\n" + string.Join("\n", lines);
    }

    private static string EventLine(ConversationEventFacts @event)
    {
        var description = string.IsNullOrWhiteSpace(@event.Description) ? null : $"beskrivning: {@event.Description}";
        var display = string.Join(", ", new[] { @event.WeekdayDate, @event.Time, @event.Place, description }.Where(part => part is not null));
        var iso = new List<string>(4) { $"dag: {@event.IsoDate}" };
        if (@event.StartIso is not null)
        {
            iso.Add($"start: {@event.StartIso}");
        }

        if (@event.EndIso is not null)
        {
            iso.Add($"slut: {@event.EndIso}");
        }

        if (@event.TimeZone is not null)
        {
            iso.Add($"tidszon: {@event.TimeZone}");
        }

        return $"- {@event.Title} — {display} [{string.Join(", ", iso)}]";
    }

    private string AcceptableTextOrTemplate(ConversationFacts facts, string? text)
    {
        // An out-of-purpose marker selects the fixed owner-approved text (LLM-009), never LLM worded variation.
        if (PurposeKeepingReply.TextForMarker(text) is { } purposeText)
        {
            return purposeText;
        }

        // A not-understood marker selects the fixed reply with what it can help with and an example (SLK-008).
        if (NotUnderstoodReply.TextForMarker(text) is { } notUnderstoodText)
        {
            return notUnderstoodText;
        }

        if (text is { Length: > 0 } acceptableText &&
            ConversationAnswerValidator.IsAcceptable(facts, acceptableText, _options.MaxCharacters))
        {
            return acceptableText;
        }

        _logger.LogWarning("LLM conversation answer ({Length} characters) failed validation; sending standard template.", text?.Length ?? 0);
        return ConversationTemplateBuilder.Build(facts);
    }
}
