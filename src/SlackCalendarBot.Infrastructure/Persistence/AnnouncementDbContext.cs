using Microsoft.EntityFrameworkCore;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Domain.Logging;

namespace SlackCalendarBot.Infrastructure.Persistence;

public class AnnouncementDbContext : DbContext
{
    public AnnouncementDbContext(DbContextOptions<AnnouncementDbContext> options)
        : base(options)
    {
    }

    public DbSet<SentReminder> SentReminders => Set<SentReminder>();
    public DbSet<LogEntry> LogEntries => Set<LogEntry>();
    public DbSet<Setting> Settings => Set<Setting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AnnouncementDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }

}
