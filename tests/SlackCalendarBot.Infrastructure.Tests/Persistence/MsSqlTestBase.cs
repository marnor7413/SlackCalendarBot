using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SlackCalendarBot.Infrastructure.Persistence;
using Testcontainers.MsSql;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Persistence;

public abstract class MsSqlTestBase : IAsyncLifetime
{
    private const string MsSqlImage = "mcr.microsoft.com/mssql/server:2022-CU14-ubuntu-22.04";

    private MsSqlContainer? _msSqlContainer;

    protected async Task<DbContextOptions<AnnouncementDbContext>> CreateDbContextOptionsAsync()
    {
        if (_msSqlContainer is null)
        {
            throw new InvalidOperationException(
                "The test container was not started. Set RUN_DATABASE_TESTS=true to run database tests.");
        }

        return new DbContextOptionsBuilder<AnnouncementDbContext>()
            .UseSqlServer(_msSqlContainer.GetConnectionString())
            .Options;
    }

    protected async Task<AnnouncementDbContext> CreateDbContextAsync()
    {
        var context = new AnnouncementDbContext(await CreateDbContextOptionsAsync());

        // Ensure database is created and migrations are applied
        await context.Database.MigrateAsync();

        return context;
    }

    public async ValueTask InitializeAsync()
    {
        // Only run if RUN_DATABASE_TESTS is true
        if (Environment.GetEnvironmentVariable("RUN_DATABASE_TESTS") != "true")
        {
            Assert.Skip("Skipping database tests: RUN_DATABASE_TESTS is not set to true");
        }

        // Build() validates that Docker is available, so it may only run when the test will run.
        _msSqlContainer = new MsSqlBuilder(MsSqlImage).Build();

        await _msSqlContainer.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_msSqlContainer is null)
        {
            return;
        }

        await _msSqlContainer.StopAsync();
    }
}
