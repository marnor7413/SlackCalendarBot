using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SlackCalendarBot.Infrastructure.Persistence;

public sealed class AnnouncementDbContextFactory : IDesignTimeDbContextFactory<AnnouncementDbContext>
{
    public AnnouncementDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__SlackCalendarBot") 
            ?? "Server=(localdb)\\mssqllocaldb;Database=SlackCalendarBot;Trusted_Connection=True;MultipleActiveResultSets=true";

        var optionsBuilder = new DbContextOptionsBuilder<AnnouncementDbContext>();
        optionsBuilder.UseSqlServer(connectionString);

        return new AnnouncementDbContext(optionsBuilder.Options);
    }
}
