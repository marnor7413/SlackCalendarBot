using System.Globalization;
using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Application.Features.ComposeConversationAnswer;

/// <summary>
/// The facts of a conversation question (CAL-005): the member's message and the upcoming events'
/// data (LLM-007), the only material the LLM may use, and the basis for validating its text and
/// for the Swedish template (LLM-011).
/// </summary>
public sealed record ConversationFacts
{
    /// <summary>The member's message, exactly as it was sent.</summary>
    public required string MemberMessage { get; init; }

    /// <summary>
    /// Today's date in the calendar's time zone (LLM-005), as ISO 8601 (yyyy-MM-dd). Given to the LLM
    /// so that "today" is never decided by the LLM itself (LLM-007).
    /// </summary>
    public required string TodayIsoDate { get; init; }

    /// <summary>
    /// The events of the next 30 days (CAL-005), in the given order, closest first. Empty when the
    /// period has no events, in which case the answer is that there are none.
    /// </summary>
    public required IReadOnlyList<ConversationEventFacts> Events { get; init; }

    public static ConversationFacts Create(string? memberMessage, DateOnly today, IReadOnlyList<CalendarEvent> events)
    {
        if (string.IsNullOrWhiteSpace(memberMessage))
        {
            throw new ArgumentException("The member message is required.", nameof(memberMessage));
        }

        return new ConversationFacts
        {
            MemberMessage = memberMessage,
            TodayIsoDate = today.ToString("yyyy-MM-dd"),
            Events = events.Select(ConversationEventFacts.Create).ToList()
        };
    }
}

/// <summary>
/// The facts of one upcoming event (LLM-007): display-ready Swedish text (LLM-011) and the ISO
/// dates and times the LLM may hand to the date and time tool (LLM-005).
/// </summary>
public sealed record ConversationEventFacts
{
    /// <summary>The event title, exactly as stored.</summary>
    public required string Title { get; init; }

    /// <summary>Swedish weekday and date, e.g. "måndag 11 jan". For display; calculations use the ISO dates (LLM-005).</summary>
    public required string WeekdayDate { get; init; }

    /// <summary>Swedish time text, e.g. "kl. 18:00–20:00" or "kl. 19:00". Null for all-day events.</summary>
    public string? Time { get; init; }

    /// <summary>The event place, or null when the event has none.</summary>
    public string? Place { get; init; }

    /// <summary>The event description, exactly as stored, or null when the event has none.</summary>
    public string? Description { get; init; }

    /// <summary>The event date, ISO 8601 (yyyy-MM-dd), for the date and time tool (LLM-005).</summary>
    public required string IsoDate { get; init; }

    /// <summary>The event start, ISO 8601 (yyyy-MM-ddTHH:mm), or null for all-day events.</summary>
    public string? StartIso { get; init; }

    /// <summary>The event end, ISO 8601 (yyyy-MM-ddTHH:mm), or null for all-day events or events without an end time.</summary>
    public string? EndIso { get; init; }

    /// <summary>The event's IANA time zone, e.g. "Europe/Stockholm" (LLM-005). Null for all-day events.</summary>
    public string? TimeZone { get; init; }

    public static ConversationEventFacts Create(CalendarEvent @event)
    {
        return new ConversationEventFacts
        {
            Title = @event.Summary,
            WeekdayDate = SwedishDate(@event.Start.Date),
            Time = TimeText(@event),
            Place = @event.Location,
            Description = @event.Description,
            IsoDate = @event.Start.Date.ToString("yyyy-MM-dd"),
            StartIso = @event.Start.Time is { } start ? $"{@event.Start.Date:yyyy-MM-dd}T{start:HH:mm}" : null,
            EndIso = @event.End.Time is { } end ? $"{@event.End.Date:yyyy-MM-dd}T{end:HH:mm}" : null,
            TimeZone = @event.Start.TimeZone
        };
    }

    private static string? TimeText(CalendarEvent @event)
    {
        if (@event.Start.Time is not { } start)
        {
            return null;
        }

        if (@event.End.Time is not { } end)
        {
            return $"kl. {start:HH:mm}";
        }

        return $"kl. {start:HH:mm}–{end:HH:mm}";
    }

    private static string SwedishDate(DateOnly date)
    {
        // The weekday comes from a fixed Swedish culture, never the server's locale.
        var weekday = date.ToString("dddd", SwedishCulture);
        return $"{weekday} {date.Day} {SwedishMonthAbbreviations[date.Month - 1]}";
    }

    private static readonly CultureInfo SwedishCulture = CultureInfo.GetCultureInfo("sv-SE");
    private static readonly string[] SwedishMonthAbbreviations = { "jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec" };
}
