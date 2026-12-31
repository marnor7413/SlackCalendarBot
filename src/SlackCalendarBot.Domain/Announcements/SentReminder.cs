using System;

namespace SlackCalendarBot.Domain.Announcements;

public sealed class SentReminder
{
    public Guid Id { get; set; }
    public string EventId { get; set; } = null!;
    public string EventName { get; set; } = null!; // ANN-014: the event title, so sent reminders can be traced to the event
    public string StartAsText { get; set; } = null!;
    public ReminderType Type { get; set; }
    public SentReminderStatus Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? SentAtUtc { get; set; }
}
