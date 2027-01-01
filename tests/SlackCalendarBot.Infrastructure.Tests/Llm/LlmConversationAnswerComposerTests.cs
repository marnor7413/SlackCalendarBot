using System.Net.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Features.ComposeConversationAnswer;
using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Llm;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Llm;

public sealed class LlmConversationAnswerComposerTests
{
    private const string ValidText = "Prova är på onsdag 14 maj, kl. 18:00–20:00 i Församlingshemmet.";

    private static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Stockholm");

    private static readonly string[] AllTools =
    [
        "days_between", "add_days", "add_weeks", "add_months", "weekday", "add_time", "time_between", "calculator"
    ];

    [Fact]
    public async Task ComposeAsync_WhenTextIsValid_ReturnsLlmText_Llm007_Llm010()
    {
        var facts = Facts();
        var client = new FakeChatClient(ValidText);
        var composer = Composer(client);

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(ValidText, text);
        // All date, time and number calculations must be offered as tools, never done by the LLM itself (LLM-005, LLM-006, LLM-008, LLM-007).
        Assert.All(AllTools, tool => Assert.Contains(tool, client.OfferedTools));
        Assert.Equal(2, client.CallCount);
        // The tool result must come back to the model before the final answer.
        Assert.Contains(client.SecondCallMessages, m => m.Contents.OfType<FunctionResultContent>().Any());
    }

    [Fact]
    public async Task ComposeAsync_WhenTextIsSwedishMarker_SendsFixedSwedishReply_Llm009()
    {
        var facts = Facts();
        var composer = Composer(new FakeChatClient(PurposeKeepingReply.SwedishMarker));

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(PurposeKeepingReply.Swedish, text);
    }

    [Fact]
    public async Task ComposeAsync_WhenTextIsEnglishMarker_SendsFixedEnglishReply_Llm009()
    {
        var facts = Facts();
        var composer = Composer(new FakeChatClient(PurposeKeepingReply.EnglishMarker));

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(PurposeKeepingReply.English, text);
    }

    [Fact]
    public async Task ComposeAsync_InstructionsKeepGeneralOutOfPurposeTrigger_Llm009()
    {
        var facts = Facts();
        var client = new FakeChatClient(ValidText);
        var composer = Composer(client);

        _ = await composer.ComposeAsync(facts, CancellationToken.None);

        // An out-of-purpose question gets the fixed reply selected by its marker (LLM-009),
        // so the instructions must keep the general trigger for questions about something other than the events.
        Assert.Contains("Om frågan handlar om något annat än föreningens händelser", client.Instructions);
        Assert.Contains("OUT_OF_PURPOSE:SWEDISH", client.Instructions);
        Assert.Contains("OUT_OF_PURPOSE:ENGLISH", client.Instructions);
    }

    [Fact]
    public async Task ComposeAsync_InstructionsGiveDescriptions_AndAnswerDetailQuestionsDirectly_Llm013()
    {
        var baseFacts = Facts();
        var facts = baseFacts with
        {
            Events =
            [
                baseFacts.Events[0] with { Description = "Provan hålls i kyrkans matsal." }
            ]
        };
        var client = new FakeChatClient(ValidText);
        var composer = Composer(client);

        _ = await composer.ComposeAsync(facts, CancellationToken.None);

        // The facts given to the LLM must carry the event's stored description (LLM-007 material, LLM-013).
        Assert.Contains("beskrivning: Provan hålls i kyrkans matsal.", client.Instructions);
        // A detail question, for example about descriptions, is answered directly naming the event, instead of repeating the list (LLM-013).
        Assert.Contains("svara direkt på just den frågan", client.Instructions);
        Assert.Contains("namnge händelsen", client.Instructions);
        Assert.Contains("inte har beskrivning", client.Instructions);
    }

    [Fact]
    public async Task ComposeAsync_InstructionsListEventsOnePerLine_Llm014()
    {
        var facts = Facts();
        var client = new FakeChatClient(ValidText);
        var composer = Composer(client);

        _ = await composer.ComposeAsync(facts, CancellationToken.None);

        // Live test 2027-01-01: the upcoming-events answer was a list in Swedish but a semicolon one-liner in English.
        // Both were LLM-written text (the send path keeps line breaks, the code template is Swedish only), and the
        // instructions said nothing about layout, so the model ran the list onto one line (LLM-014).
        Assert.Contains("en händelse per rad", client.Instructions);
    }

    [Fact]
    public async Task ComposeAsync_WhenTextIsNotUnderstoodSwedishMarker_SendsFixedSwedishReply_Slk008()
    {
        var facts = Facts();
        var composer = Composer(new FakeChatClient(NotUnderstoodReply.SwedishMarker));

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(NotUnderstoodReply.Swedish, text);
    }

    [Fact]
    public async Task ComposeAsync_WhenTextIsNotUnderstoodEnglishMarker_SendsFixedEnglishReply_Slk008()
    {
        var facts = Facts();
        var composer = Composer(new FakeChatClient(NotUnderstoodReply.EnglishMarker));

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(NotUnderstoodReply.English, text);
    }

    [Fact]
    public async Task ComposeAsync_WhenTextIsEmpty_SendsTemplateInstead_Llm011()
    {
        var facts = Facts();
        var composer = Composer(new FakeChatClient(""));

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(ConversationTemplateBuilder.Build(facts), text);
    }

    [Fact]
    public async Task ComposeAsync_WhenTextExceedsMaxCharacters_SendsTemplateInstead_Llm010()
    {
        var facts = Facts();
        var composer = Composer(new FakeChatClient(ValidText), maxCharacters: ValidText.Length - 1);

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(ConversationTemplateBuilder.Build(facts), text);
    }

    [Fact]
    public async Task ComposeAsync_WhenTextNamesNoRealEvent_SendsTemplateInstead_Llm007()
    {
        var facts = Facts();
        // Within the length limit, but it names no real event from the calendar.
        var inventedText = "Det är en stor konferens nästa våg.";
        var composer = Composer(new FakeChatClient(inventedText));

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(ConversationTemplateBuilder.Build(facts), text);
    }

    [Fact]
    public async Task ComposeAsync_WhenClientThrows_SendsTemplateInstead_Llm011()
    {
        var facts = Facts();
        var client = new FakeChatClient(finalText: null, exceptionToThrow: new HttpRequestException("Ollama unreachable"));
        var composer = Composer(client);

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(ConversationTemplateBuilder.Build(facts), text);
    }

    [Fact]
    public async Task ComposeAsync_WhenTokenIsCanceled_SendsTemplateInstead_Llm011()
    {
        var facts = Facts();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var client = new FakeChatClient(ValidText);
        var composer = Composer(client);

        var text = await composer.ComposeAsync(facts, cts.Token);

        Assert.Equal(ConversationTemplateBuilder.Build(facts), text);
    }

    private static LlmConversationAnswerComposer Composer(FakeChatClient client, int? maxCharacters = null)
    {
        var options = new LlmOptions
        {
            Endpoint = "http://localhost:11434/v1",
            Model = "qwen3.8:27b",
            MaxCharacters = maxCharacters ?? 300
        };

        return new LlmConversationAnswerComposer(
            client,
            Options.Create(options),
            new DateMathTool(TimeZone),
            NullLogger<LlmConversationAnswerComposer>.Instance);
    }

    private static ConversationFacts Facts() =>
        new()
        {
            MemberMessage = "När är provan och hur många dagar är det kvar?",
            TodayIsoDate = "2026-03-20",
            Events =
            [
                new ConversationEventFacts
                {
                    Title = "Prova",
                    WeekdayDate = "onsdag 14 maj",
                    Time = "kl. 18:00–20:00",
                    Place = "Församlingshemmet",
                    IsoDate = "2026-05-14",
                    StartIso = "2026-05-14T18:00",
                    EndIso = "2026-05-14T20:00",
                    TimeZone = "Europe/Stockholm"
                }
            ]
        };

    private sealed class FakeChatClient : IChatClient
    {
        public FakeChatClient(string? finalText, Exception? exceptionToThrow = null)
        {
            FinalText = finalText ?? "";
            ExceptionToThrow = exceptionToThrow;
        }

        public string FinalText { get; }

        public Exception? ExceptionToThrow { get; }

        public int CallCount { get; private set; }

        public IList<ChatMessage> SecondCallMessages { get; private set; } = [];

        public HashSet<string> OfferedTools { get; } = new();

        public string? Instructions { get; private set; }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ExceptionToThrow is not null) throw ExceptionToThrow;

            CallCount++;
            if (options?.Tools is not null)
            {
                foreach (var tool in options.Tools)
                {
                    OfferedTools.Add(tool.Name);
                }
            }

            Instructions = options?.Instructions;

            var list = messages.ToList();
            if (CallCount >= 2)
            {
                SecondCallMessages = list;
            }

            if (list.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Any())
            {
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [new TextContent(FinalText)])));
            }

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent("call-1", "days_between",
                    new Dictionary<string, object?> { ["fromDate"] = "2026-03-20", ["toDate"] = "2026-05-14" })])));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options, CancellationToken cancellationToken)
            => throw new NotImplementedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
