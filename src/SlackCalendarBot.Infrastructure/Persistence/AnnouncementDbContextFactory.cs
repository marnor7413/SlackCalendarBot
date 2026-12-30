using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SlackCalendarBot.Infrastructure.Persistence;

public sealed class AnnouncementDbContextFactory : IDesignTimeDbContextFactory<AnnouncementDbContext>
{
    public AnnouncementDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AnnouncementDbContext>();
        optionsBuilder.UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=SlackCalendarBot;Trusted_Connection=True;MultipleActiveResultSets=true");

        return new AnnouncementDbContext(optionsBuilder.Options);
    }
}
