namespace SlackCalendarBot.Application.Features.ComposeConversationAnswer;

/// <summary>
/// The Swedish template answers (LLM-011): always sendable Swedish text used when the LLM does not
/// deliver an acceptable answer — unavailable, timed out, or its text failed validation (LLM-007,
/// LLM-010). The member asked about the upcoming events (CAL-005), so the template lists them, or
/// says there are none.
/// </summary>
public static class ConversationTemplateBuilder
{
    public static string Build(ConversationFacts facts)
    {
        if (facts.Events.Count == 0)
        {
            return "Vi har inga kommande händelser just nu.";
        }

        var lines = new List<string>(facts.Events.Count + 1)
        {
            "Kommande händelser:"
        };
        foreach (var eventFacts in facts.Events)
        {
            lines.Add($"{eventFacts.Title} — {eventFacts.WeekdayDate}{EventTail(eventFacts)}");
        }

        return string.Join("\n", lines);
    }

    // Like the reminder template: the time if there is one, then the place, then the description if there is one.
    private static string EventTail(ConversationEventFacts eventFacts)
    {
        var tail = string.Empty;
        if (eventFacts.Time is not null)
        {
            tail += $", {eventFacts.Time}";
        }

        if (eventFacts.Place is not null)
        {
            tail += $", {eventFacts.Place}";
        }

        if (!string.IsNullOrWhiteSpace(eventFacts.Description))
        {
            tail += $", beskrivning: {eventFacts.Description}";
        }

        return tail;
    }
}
