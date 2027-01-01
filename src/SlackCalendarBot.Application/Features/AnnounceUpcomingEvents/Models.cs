using SlackCalendarBot.Domain.Announcements;

namespace SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;

public record Reminder(
    string EventId,
    string EventName, // ANN-014: the event title, stored with the sent reminder
    string StartAsText,
    ReminderType Type,
    string Message);

public record SentReminderDto(
    string EventId,
    string EventName,
    string StartAsText,
    ReminderType Type,
    DateTimeOffset SentAt);
