using System.Globalization;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;

/// <summary>
/// The stored facts of a due reminder (ANN-006, ANN-012): the only material the LLM may use,
/// and the basis for validating its text and for the standard template.
/// </summary>
public sealed record ReminderFacts
{
    private static readonly CultureInfo SwedishCulture = CultureInfo.GetCultureInfo("sv-SE");

    /// <summary>The reminder type; decides which facts and which template belong to it.</summary>
    public required ReminderType Type { get; init; }

    /// <summary>The event title, exactly as stored.</summary>
    public required string Title { get; init; }

    /// <summary>Swedish weekday and date, e.g. "måndag 11 jan". For registration reminders, the registration deadline date.</summary>
    public required string WeekdayDate { get; init; }

    /// <summary>Swedish time text, e.g. "kl. 18:00–20:00" or "kl. 19:00". Null when the event has no time.</summary>
    public string? Time { get; init; }

    /// <summary>The event place, or null when the event has none.</summary>
    public string? Place { get; init; }

    public static ReminderFacts Create(CalendarEvent @event, ReminderType type)
    {
        switch (type)
        {
            case ReminderType.SevenDays or ReminderType.DayBefore or ReminderType.Late:
                return new ReminderFacts
                {
                    Type = type,
                    Title = @event.Summary,
                    WeekdayDate = SwedishDate(@event.Start.Date),
                    Time = EventTimeText(@event),
                    Place = @event.Location
                };

            case ReminderType.OneHour:
                return new ReminderFacts
                {
                    Type = type,
                    Title = @event.Summary,
                    WeekdayDate = SwedishDate(@event.Start.Date),
                    // The one-hour template shows only the start time.
                    Time = @event.Start.Time is { } start ? $"kl. {start:HH:mm}" : null,
                    // The one-hour template has no place.
                    Place = null
                };

            case ReminderType.RegistrationSevenDays or ReminderType.RegistrationDeadline:
                if (@event.RegistrationDeadline is not { } registrationDeadline)
                {
                    throw new ArgumentException("Registration reminders require the event to have a registration deadline.", nameof(@event));
                }

                return new ReminderFacts
                {
                    Type = type,
                    Title = @event.Summary,
                    // Registration reminders are due on the deadline, so the deadline is their date.
                    WeekdayDate = SwedishDate(registrationDeadline),
                    Time = null,
                    Place = null
                };

            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown reminder type.");
        }
    }

    private static string? EventTimeText(CalendarEvent @event)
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
        // Swedish month abbreviations carry no period, unlike the "MMM" form .NET uses for the Swedish culture.
        var weekday = date.ToString("dddd", SwedishCulture);
        return $"{weekday} {date.Day} {SwedishMonthAbbreviations[date.Month - 1]}";
    }

    private static readonly string[] SwedishMonthAbbreviations = { "jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec" };
}
