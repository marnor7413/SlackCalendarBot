using SlackCalendarBot.Domain.Announcements;

namespace SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;

/// <summary>
/// The standard template reminders: always sendable Swedish text used when the LLM text is
/// missing, has wrong facts, exceeds the configured maximum, or does not arrive in time (ANN-013).
/// </summary>
public static class ReminderTemplateBuilder
{
    public static string Build(ReminderFacts facts)
    {
        return facts.Type switch
        {
            ReminderType.SevenDays => $"Påminnelse: {facts.Title} om sju dagar {EventTail(facts)}",
            ReminderType.DayBefore => $"Påminnelse: {facts.Title} imorgon {EventTail(facts)}",
            ReminderType.Late => $"Påminnelse: {facts.Title} i dag {EventTail(facts)}",
            ReminderType.OneHour => $"Påminnelse: {facts.Title} om en timme — {facts.WeekdayDate}, {facts.Time}",
            ReminderType.RegistrationSevenDays => $"Påminnelse: anmäl dig till {facts.Title} — sista dag {facts.WeekdayDate}",
            ReminderType.RegistrationDeadline => $"Påminnelse: sista dagen att anmäla sig till {facts.Title} — {facts.WeekdayDate}",
            _ => throw new ArgumentOutOfRangeException(nameof(facts.Type), facts.Type, "Unknown or unsupported reminder type.")
        };
    }

    // "— <värde> <datum>", then the time if there is one, then the place, place last.
    private static string EventTail(ReminderFacts facts)
    {
        var tail = $"— {facts.WeekdayDate}";
        if (facts.Time is not null)
        {
            tail += $", {facts.Time}";
        }

        if (facts.Place is not null)
        {
            tail += $", {facts.Place}";
        }

        return tail;
    }
}
