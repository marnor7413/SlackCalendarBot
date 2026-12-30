namespace SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;

/// <summary>
/// Checks that the LLM text keeps the stored facts exact (ANN-006) and stays within the
/// configured maximum length (ANN-013). Text that fails the check must not be sent;
/// the standard template is sent instead.
/// </summary>
public static class ReminderTextValidator
{
    public static bool IsAcceptable(ReminderFacts facts, string? text, int maxCharacters)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        if (text.Length > maxCharacters)
        {
            return false;
        }

        foreach (var requiredFact in RequiredFacts(facts))
        {
            if (!text.Contains(requiredFact, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static IEnumerable<string> RequiredFacts(ReminderFacts facts)
    {
        yield return facts.Title;
        yield return facts.WeekdayDate;
        if (facts.Time is not null)
        {
            yield return facts.Time;
        }

        if (facts.Place is not null)
        {
            yield return facts.Place;
        }
    }
}
