using System;
using System.Threading.Tasks;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents.Persistence;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Infrastructure.Persistence.Repositories;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Persistence;

public sealed class SentReminderRepositoryTests : MsSqlTestBase
{
    [Fact]
    public async Task SaveReminderAsync_ShouldPersistReminder()
    {
        // Arrange
        using var context = await CreateDbContextAsync();
        var repository = new SentReminderRepository(context);
        var reminder = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "evt_123",
            StartAsText = "2026-12-31 10:00",
            Type = ReminderType.OneHour,
            Status = SentReminderStatus.Sent,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        // Act
        await repository.SaveReminderAsync(reminder);

        // Assert
        var exists = await repository.HasReminderBeenSentAsync("evt_123", ReminderType.OneHour);
        Assert.True(exists);
    }

    [Fact]
    public async Task HasReminderBeenSentAsync_ShouldReturnFalse_WhenNotSaved()
    {
        // Arrange
        using var context = await CreateDbContextAsync();
        var repository = new SentReminderRepository(context);

        // Act
        var exists = await repository.HasReminderBeenSentAsync("non_existent", ReminderType.SevenDays);

        // Assert
        Assert.False(exists);
    }

    [Fact]
    public async Task HasReminderBeenSentAsync_ShouldReturnTrue_OnlyForExactType()
    {
        // Arrange
        using var context = await CreateDbContextAsync();
        var repository = new SentReminderRepository(context);
        var reminder = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "evt_123",
            StartAsText = "2026-12-31 10:00",
            Type = ReminderType.OneHour,
            Status = SentReminderStatus.Sent,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        await repository.SaveReminderAsync(reminder);

        // Act
        var existsOneHour = await repository.HasReminderBeenSentAsync("evt_123", ReminderType.OneHour);
        var existsSevenDays = await repository.HasReminderBeenSentAsync("evt_123", ReminderType.SevenDays);

        // Assert
        Assert.True(existsOneHour);
        Assert.False(existsSevenDays);
    }
}
