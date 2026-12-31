using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents.Persistence;
using SlackCalendarBot.Domain.Announcements;
using SlackCalendarBot.Infrastructure.Persistence.Repositories;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Persistence;

public sealed class SentReminderRepositoryTests : MsSqlTestBase
{
    [Fact]
    public async Task SavePendingReminderAsync_ShouldPersistReminder()
    {
        // Arrange
        using var context = await CreateDbContextAsync();
        var repository = new SentReminderRepository(context);
        var reminder = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "evt_123",
            EventName = "Teammeeting",
            StartAsText = "2026-12-31 10:00",
            Type = ReminderType.OneHour,
            Status = SentReminderStatus.Pending,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        // Act
        var result = await repository.SavePendingReminderAsync(reminder, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result);
        var reminders = await repository.GetRemindersForEventsAsync(new[] { "evt_123" }, TestContext.Current.CancellationToken);
        Assert.Single(reminders);
        Assert.Equal("evt_123", reminders[0].EventId);
        Assert.Equal("Teammeeting", reminders[0].EventName); // ANN-014: the event name survives a round trip
    }

    [Fact]
    public async Task SavePendingReminderAsync_ShouldReturnFalse_WhenAlreadyExists()
    {
        // Arrange
        using var context = await CreateDbContextAsync();
        var repository = new SentReminderRepository(context);
        var reminder1 = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "evt_123",
            EventName = "Teammeeting",
            StartAsText = "2026-12-31 10:00",
            Type = ReminderType.OneHour,
            Status = SentReminderStatus.Pending,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        await repository.SavePendingReminderAsync(reminder1, TestContext.Current.CancellationToken);

        var reminder2 = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "evt_123",
            EventName = "Teammeeting",
            StartAsText = "2026-12-31 10:00",
            Type = ReminderType.OneHour,
            Status = SentReminderStatus.Pending,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        // Act
        var result = await repository.SavePendingReminderAsync(reminder2, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result);
        var reminders = await repository.GetRemindersForEventsAsync(new[] { "evt_123" }, TestContext.Current.CancellationToken);
        Assert.Single(reminders);
    }

    [Fact]
    public async Task SavePendingReminderAsync_ShouldBeCaseSensitive_BasedOnCollation()
    {
        // Arrange
        using var context = await CreateDbContextAsync();
        var repository = new SentReminderRepository(context);
        var reminder1 = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "evt_123",
            EventName = "Teammeeting",
            StartAsText = "2026-12-31 10:00",
            Type = ReminderType.OneHour,
            Status = SentReminderStatus.Pending,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        await repository.SavePendingReminderAsync(reminder1, TestContext.Current.CancellationToken);

        var reminder2 = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "EVT_123",
            EventName = "Teammeeting",
            StartAsText = "2026-12-31 10:00",
            Type = ReminderType.OneHour,
            Status = SentReminderStatus.Pending,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        // Act
        var result = await repository.SavePendingReminderAsync(reminder2, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result);
        var reminders =
            await repository.GetRemindersForEventsAsync(new[] { "evt_123", "EVT_123" }, TestContext.Current.CancellationToken);
        Assert.Equal(2, reminders.Count);
    }

    [Fact]
    public async Task MarkAsSentAsync_ShouldUpdateStatusAndTimestamp()
    {
        // Arrange
        using var context = await CreateDbContextAsync();
        var repository = new SentReminderRepository(context);
        var reminder = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "evt_123",
            EventName = "Teammeeting",
            StartAsText = "2026-12-31 10:00",
            Type = ReminderType.OneHour,
            Status = SentReminderStatus.Pending,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        await repository.SavePendingReminderAsync(reminder, TestContext.Current.CancellationToken);

        // Act
        await repository.MarkAsSentAsync("evt_123", "2026-12-31 10:00", ReminderType.OneHour, TestContext.Current.CancellationToken);

        // Assert
        var reminders = await repository.GetRemindersForEventsAsync(new[] { "evt_123" }, TestContext.Current.CancellationToken);
        Assert.Single(reminders);
        Assert.Equal(SentReminderStatus.Sent, reminders[0].Status);
        Assert.NotNull(reminders[0].SentAtUtc);
    }

    [Fact]
    public async Task RemovePendingReminderAsync_ShouldDeletePendingReminder()
    {
        // Arrange
        using var context = await CreateDbContextAsync();
        var repository = new SentReminderRepository(context);
        var reminder = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "evt_123",
            EventName = "Teammeeting",
            StartAsText = "2026-12-31 10:00",
            Type = ReminderType.OneHour,
            Status = SentReminderStatus.Pending,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        await repository.SavePendingReminderAsync(reminder, TestContext.Current.CancellationToken);

        // Act
        await repository.RemovePendingReminderAsync(
            "evt_123",
            "2026-12-31 10:00",
            ReminderType.OneHour,
            TestContext.Current.CancellationToken);

        // Assert
        var reminders = await repository.GetRemindersForEventsAsync(new[] { "evt_123" }, TestContext.Current.CancellationToken);
        Assert.Empty(reminders);
    }

    [Fact]
    public async Task RemovePendingReminderAsync_ShouldNotDeleteSentReminder()
    {
        // Arrange
        using var context = await CreateDbContextAsync();
        var repository = new SentReminderRepository(context);
        var reminder = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "evt_123",
            EventName = "Teammeeting",
            StartAsText = "2026-12-31 10:00",
            Type = ReminderType.OneHour,
            Status = SentReminderStatus.Sent,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        await repository.SavePendingReminderAsync(reminder, TestContext.Current.CancellationToken);

        // Act
        await repository.RemovePendingReminderAsync(
            "evt_123",
            "2026-12-31 10:00",
            ReminderType.OneHour,
            TestContext.Current.CancellationToken);

        // Assert
        var reminders = await repository.GetRemindersForEventsAsync(new[] { "evt_123" }, TestContext.Current.CancellationToken);
        Assert.Single(reminders);
    }

    [Fact]
    public async Task GetRemindersForEventsAsync_ShouldReturnRemindersForMultipleEvents()
    {
        // Arrange
        using var context = await CreateDbContextAsync();
        var repository = new SentReminderRepository(context);
        var reminder1 = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "evt_1",
            EventName = "Teammeeting",
            StartAsText = "2026-12-31 10:00",
            Type = ReminderType.OneHour,
            Status = SentReminderStatus.Pending,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        var reminder2 = new SentReminder
        {
            Id = Guid.NewGuid(),
            EventId = "evt_2",
            EventName = "Teammeeting",
            StartAsText = "2026-12-31 11:00",
            Type = ReminderType.SevenDays,
            Status = SentReminderStatus.Pending,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        await repository.SavePendingReminderAsync(reminder1, TestContext.Current.CancellationToken);
        await repository.SavePendingReminderAsync(reminder2, TestContext.Current.CancellationToken);

        // Act
        var reminders =
            await repository.GetRemindersForEventsAsync(new[] { "evt_1", "evt_2" }, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, reminders.Count);
        Assert.Contains(reminders, r => r.EventId == "evt_1");
        Assert.Contains(reminders, r => r.EventId == "evt_2");
    }
}
