using Microsoft.Data.SqlClient;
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

    public async Task<IReadOnlyList<SentReminder>> GetRemindersForEventsAsync(
        IEnumerable<string> eventIds, 
        CancellationToken cancellationToken = default)
    {
        return await _context.SentReminders
            .Where(r => eventIds.Contains(r.EventId))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> SavePendingReminderAsync(SentReminder reminder, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.SentReminders.Add(reminder);
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
        {
            _context.Entry(reminder).State = EntityState.Detached;
            return false;
        }
    }

    public async Task MarkAsSentAsync(string eventId, string startAsText, ReminderType type, CancellationToken cancellationToken = default)
    {
        var reminder = await _context.SentReminders
            .FirstOrDefaultAsync(r => r.EventId == eventId && r.StartAsText == startAsText && r.Type == type, cancellationToken);

        if (reminder != null)
        {
            reminder.Status = SentReminderStatus.Sent;
            reminder.SentAtUtc = DateTimeOffset.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task RemovePendingReminderAsync(string eventId, string startAsText, ReminderType type, CancellationToken cancellationToken = default)
    {
        var reminder = await _context.SentReminders
            .FirstOrDefaultAsync(r => r.EventId == eventId && r.StartAsText == startAsText && r.Type == type, cancellationToken);

        if (reminder != null && reminder.Status == SentReminderStatus.Pending)
        {
            _context.SentReminders.Remove(reminder);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
