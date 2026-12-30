using SlackCalendarBot.Domain.Announcements;

namespace SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;

public record Reminder(
    string EventId,
    string StartAsText,
    ReminderType Type,
    string Message);

public record SentReminderDto(
    string EventId,
    string StartAsText,
    ReminderType Type,
    DateTimeOffset SentAt);
