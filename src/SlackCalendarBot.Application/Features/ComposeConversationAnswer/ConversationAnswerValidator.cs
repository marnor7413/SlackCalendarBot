namespace SlackCalendarBot.Application.Features.ComposeConversationAnswer;

/// <summary>
/// Checks an LLM answer: not empty and within the configured maximum length (LLM-010), and — when
/// the facts contain events — names at least one real event (LLM-007, the LLM must not invent
/// events). Text that fails the check must not be sent; the Swedish template (LLM-011) is sent instead.
/// </summary>
public static class ConversationAnswerValidator
{
    public static bool IsAcceptable(ConversationFacts facts, string? text, int maxCharacters)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        if (text.Length > maxCharacters)
        {
            return false;
        }

        if (facts.Events.Count > 0 && !HasRealEventTitle(facts, text))
        {
            return false;
        }

        return true;
    }

    private static bool HasRealEventTitle(ConversationFacts facts, string text)
    {
        return facts.Events.Any(eventFacts => text.Contains(eventFacts.Title, StringComparison.OrdinalIgnoreCase));
    }
}
