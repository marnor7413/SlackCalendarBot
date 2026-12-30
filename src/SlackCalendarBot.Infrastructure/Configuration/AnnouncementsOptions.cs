namespace SlackCalendarBot.Infrastructure.Configuration;

public sealed record AnnouncementsOptions
{
    public const string Section = "Announcements";

    /// <summary>
    /// How often the worker checks for reminders that are due.
    /// The rules require reminders at 09:00 and about one hour before, so this must stay
    /// well below an hour.
    /// </summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromMinutes(20);

    /// <summary>
    /// How many days ahead the worker looks for events to remind about.
    /// 28 covers the 7-day-before rule plus registration deadlines with headroom.
    /// </summary>
    public int PreviewDays { get; init; } = 28;
}
