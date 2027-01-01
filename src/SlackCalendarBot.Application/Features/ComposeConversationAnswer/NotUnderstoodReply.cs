namespace SlackCalendarBot.Application.Features.ComposeConversationAnswer;

/// <summary>
/// The fixed not-understood reply (SLK-008) and the LLM marker that selects it: the LLM decides that
/// it could not understand the question and which language to reply in (LLM-001), and the code sends
/// the fixed text, which tells what it can help with and gives an example (SLK-008).
/// </summary>
public static class NotUnderstoodReply
{
    public const string Swedish = "Nu fattade jag inte riktigt frågan. Jag hjälper till med föreningens kalender. Fråga gärna om kommande händelser, till exempel: \"Vilka händelser har vi närmaste 30 dagar?\"";

    public const string English = "I didn't quite understand that question. I help with the association's calendar. Ask me about upcoming events, for example: \"What events do we have in the next 30 days?\"";

    /// <summary>The exact reply the LLM returns for a question it could not understand, with the language the LLM decided (LLM-001).</summary>
    public const string SwedishMarker = "NOT_UNDERSTOOD:SWEDISH";
    public const string EnglishMarker = "NOT_UNDERSTOOD:ENGLISH";

    /// <summary>The fixed text a marker selects (SLK-008), or null when the text is not a not-understood marker.</summary>
    public static string? TextForMarker(string? text)
    {
        return text?.Trim() switch
        {
            SwedishMarker => Swedish,
            EnglishMarker => English,
            _ => null
        };
    }
}
