using Microsoft.EntityFrameworkCore;
using SlackCalendarBot.Domain.Announcements;

namespace SlackCalendarBot.Infrastructure.Persistence;

public class AnnouncementDbContext : DbContext
{
    public AnnouncementDbContext(DbContextOptions<AnnouncementDbContext> options)
        : base(options)
    {
    }

    public DbSet<SentReminder> SentReminders => Set<SentReminder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AnnouncementDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }

}
