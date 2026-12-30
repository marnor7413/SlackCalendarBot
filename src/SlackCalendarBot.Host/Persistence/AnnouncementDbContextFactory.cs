using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using SlackCalendarBot.Infrastructure.Persistence;

namespace SlackCalendarBot.Host.Persistence;

public sealed class AnnouncementDbContextFactory : IDesignTimeDbContextFactory<AnnouncementDbContext>
{
    public AnnouncementDbContext CreateDbContext(string[] args)
    {
        var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") 
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? "Production";

        var basePath = Directory.GetCurrentDirectory();
        if (!File.Exists(Path.Combine(basePath, "appsettings.json")))
        {
            var hostPath = Path.Combine(basePath, "src", "SlackCalendarBot.Host");
            if (Directory.Exists(hostPath))
            {
                basePath = hostPath;
            }
        }

        var configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .AddUserSecrets<Program>(optional: true)
            .AddJsonFile($"appsettings.{environment}.user.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("SlackCalendarBot")
            ?? throw new InvalidOperationException("Connection string 'SlackCalendarBot' is not found.");

        var optionsBuilder = new DbContextOptionsBuilder<AnnouncementDbContext>();
        optionsBuilder.UseSqlServer(connectionString);

        return new AnnouncementDbContext(optionsBuilder.Options);
    }
}