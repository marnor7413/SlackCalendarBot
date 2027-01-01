namespace SlackCalendarBot.Application.Features.ComposeConversationAnswer;

/// <summary>
/// The fixed purpose-keeping reply (LLM-009) and the LLM marker that selects it: the LLM decides
/// that a question is out of purpose and which language to reply in (LLM-001), and the code sends
/// the fixed text — the member never gets LLM worded variation (LLM-009).
/// </summary>
public static class PurposeKeepingReply
{
    public const string Swedish = "Jag hjälper bara till med föreningens kalender. Fråga gärna om kommande händelser, till exempel: \"Vilka händelser har vi närmaste 30 dagar?\"";

    public const string English = "I only help with the association's calendar. Ask me about upcoming events, for example: \"What events do we have in the next 30 days?\"";

    /// <summary>The exact reply the LLM returns for an out-of-purpose question, with the language the LLM decided (LLM-001).</summary>
    public const string SwedishMarker = "OUT_OF_PURPOSE:SWEDISH";
    public const string EnglishMarker = "OUT_OF_PURPOSE:ENGLISH";

    /// <summary>The fixed text a marker selects (LLM-009), or null when the text is not an out-of-purpose marker.</summary>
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
