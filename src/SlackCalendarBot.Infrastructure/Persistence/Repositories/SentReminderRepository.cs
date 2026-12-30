using Microsoft.EntityFrameworkCore;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents.Persistence;
using SlackCalendarBot.Domain.Announcements;

namespace SlackCalendarBot.Infrastructure.Persistence.Repositories;

public class SentReminderRepository : ISentReminderRepository
{
    private readonly AnnouncementDbContext _context;

    public SentReminderRepository(AnnouncementDbContext context)
    {
        _context = context;
    }

    public async Task<bool> HasReminderBeenSentAsync(string eventId, ReminderType type, CancellationToken cancellationToken = default)
    {
        return await _context.SentReminders
            .AnyAsync(r => r.EventId == eventId && r.Type == type, cancellationToken);
    }

    public async Task SaveReminderAsync(SentReminder reminder, CancellationToken cancellationToken = default)
    {
        _context.SentReminders.Add(reminder);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
