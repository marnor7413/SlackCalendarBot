using SlackCalendarBot.Domain.Announcements;

namespace SlackCalendarBot.Application.Features.AnnounceUpcomingEvents.Persistence;

public interface ISentReminderRepository
{
    Task<bool> HasReminderBeenSentAsync(string eventId, ReminderType type, CancellationToken cancellationToken = default);
    Task SaveReminderAsync(SentReminder reminder, CancellationToken cancellationToken = default);
}
