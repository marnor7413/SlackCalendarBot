using System.Net.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Llm;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Llm;

public sealed class LlmReminderTextComposerTests
{
    private const string ValidText = "Påminnelse: Prova på onsdag 14 maj kl. 18:00–20:00 i Församlingshemmet";

    [Fact]
    public async Task ComposeAsync_WhenTextContainsAllFacts_ReturnsLlmText_Ann013()
    {
        var facts = Facts();
        var client = new FakeChatClient(ValidText);
        var composer = Composer(client);

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(ValidText, text);
        // The facts must reach the model through the get_event_facts tool (ANN-006).
        Assert.Contains("get_event_facts", client.OfferedTools);
        Assert.Equal(2, client.CallCount);
        Assert.Contains(client.SecondCallMessages, m => m.Contents.OfType<FunctionResultContent>().Any());
    }

    [Fact]
    public async Task ComposeAsync_WhenTextIsMissingAFact_SendsTemplateInstead_Ann006()
    {
        var facts = Facts();
        // Same shape, but the stored date "onsdag 14 maj" is replaced.
        var wrongText = "Påminnelse: Prova på tisdag 13 maj kl. 18:00–20:00 i Församlingshemmet";
        var client = new FakeChatClient(wrongText);
        var composer = Composer(client);

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(ReminderTemplateBuilder.Build(facts), text);
    }

    [Fact]
    public async Task ComposeAsync_WhenTextIsEmpty_SendsTemplateInstead_Ann013()
    {
        var facts = Facts();
        var composer = Composer(new FakeChatClient(""));

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(ReminderTemplateBuilder.Build(facts), text);
    }

    [Fact]
    public async Task ComposeAsync_WhenTextExceedsMaxCharacters_SendsTemplateInstead_Ann013()
    {
        var facts = Facts();
        var client = new FakeChatClient(ValidText);
        var composer = Composer(client, maxCharacters: ValidText.Length - 1);

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(ReminderTemplateBuilder.Build(facts), text);
    }

    [Fact]
    public async Task ComposeAsync_WhenClientThrows_SendsTemplateInstead_Ann013()
    {
        var facts = Facts();
        var client = new FakeChatClient(finalText: null, exceptionToThrow: new HttpRequestException("Ollama unreachable"));
        var composer = Composer(client);

        var text = await composer.ComposeAsync(facts, CancellationToken.None);

        Assert.Equal(ReminderTemplateBuilder.Build(facts), text);
    }

    [Fact]
    public async Task ComposeAsync_WhenTokenIsCanceled_SendsTemplateInstead_Ann013()
    {
        var facts = Facts();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var client = new FakeChatClient(ValidText);
        var composer = Composer(client);

        var text = await composer.ComposeAsync(facts, cts.Token);

        Assert.Equal(ReminderTemplateBuilder.Build(facts), text);
    }

    private static LlmReminderTextComposer Composer(FakeChatClient client, int? maxCharacters = null)
    {
        var options = new LlmOptions
        {
            Endpoint = "http://localhost:11434/v1",
            Model = "qwen3.8:27b",
            MaxCharacters = maxCharacters ?? 300
        };

        return new LlmReminderTextComposer(client, Options.Create(options), NullLogger<LlmReminderTextComposer>.Instance);
    }

    private static ReminderFacts Facts() =>
        new()
        {
            Type = ReminderType.DayBefore,
            Title = "Prova",
            WeekdayDate = "onsdag 14 maj",
            Time = "kl. 18:00–20:00",
            Place = "Församlingshemmet"
        };

    private sealed class FakeChatClient : IChatClient
    {
        private readonly AIContent[] _emptyContents = [new TextContent("")];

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
                [new FunctionCallContent("call-1", "get_event_facts", new Dictionary<string, object?>())])));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options, CancellationToken cancellationToken)
            => throw new NotImplementedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
