using System;

namespace SlackCalendarBot.Domain.Announcements;

public sealed class SentReminder
{
    public Guid Id { get; set; }
    public string EventId { get; set; } = null!;
    public string StartAsText { get; set; } = null!;
    public ReminderType Type { get; set; }
    public SentReminderStatus Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? SentAtUtc { get; set; }
}
