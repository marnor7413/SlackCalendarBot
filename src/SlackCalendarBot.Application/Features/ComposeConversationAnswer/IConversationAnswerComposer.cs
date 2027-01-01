namespace SlackCalendarBot.Application.Features.ComposeConversationAnswer;

/// <summary>
/// Composes the answer to a member's question about upcoming events (CAL-005): LLM worded text built
/// only on the given facts (LLM-007), in the member's language (LLM-001), short and plain (LLM-010).
/// Out-of-purpose questions get the fixed purpose-keeping reply (LLM-009). A failed composition never
/// throws — the Swedish template is returned instead (LLM-011) — because the member's question is always answered.
/// </summary>
public interface IConversationAnswerComposer
{
    Task<string> ComposeAsync(ConversationFacts facts, CancellationToken cancellationToken);
}
