using SlackCalendarBot.Domain.Announcements;

namespace SlackCalendarBot.Application.Features.AnnounceUpcomingEvents.Persistence;

public interface ISentReminderRepository
{
    Task<IReadOnlyList<SentReminder>> GetRemindersForEventsAsync(
        IEnumerable<string> eventIds, 
        CancellationToken cancellationToken = default);

    Task<bool> SavePendingReminderAsync(SentReminder reminder, CancellationToken cancellationToken = default);

    Task MarkAsSentAsync(string eventId, string startAsText, ReminderType type, CancellationToken cancellationToken = default);

    Task RemovePendingReminderAsync(string eventId, string startAsText, ReminderType type, CancellationToken cancellationToken = default);
}
