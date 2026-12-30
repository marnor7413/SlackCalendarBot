using NSubstitute;
using SlackCalendarBot.Application.Features.ListUpcomingEvents;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Domain.Events;
using Xunit;

namespace SlackCalendarBot.Application.Tests;

public sealed class ListUpcomingEventsTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 28, 14, 30, 45, TimeSpan.Zero);

    [Fact]
    public async Task Execute_ReturnsEventsFromClient()
    {
        var events = AllDayEvent();
        var calendarClient = Substitute.For<ICalendarClient>();
        calendarClient
            .ListUpcomingEventsAsync(
                Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(events);
        var useCase = new ListUpcomingEvents(calendarClient, new FixedTimeProvider(FixedNow));

        var result = await useCase.ExecuteAsync("owner@example.com", 30, "Europe/Stockholm", CancellationToken.None);

        Assert.Same(events, result);
    }

    [Fact]
    public async Task Execute_EmptyClientResult_ReturnsEmptyList()
    {
        var calendarClient = Substitute.For<ICalendarClient>();
        calendarClient
            .ListUpcomingEventsAsync(
                Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CalendarEvent>());
        var useCase = new ListUpcomingEvents(calendarClient, new FixedTimeProvider(FixedNow));

        var result = await useCase.ExecuteAsync("owner@example.com", 30, "Europe/Stockholm", CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task Execute_PassesCalendarIdTimeZoneAndWindowFromNowToNowPlusHorizon()
    {
        var expectedEnd = FixedNow.AddDays(30);
        var calendarClient = Substitute.For<ICalendarClient>();
        calendarClient
            .ListUpcomingEventsAsync("owner@example.com", FixedNow, expectedEnd, "Europe/Stockholm", Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CalendarEvent>());
        var useCase = new ListUpcomingEvents(calendarClient, new FixedTimeProvider(FixedNow));

        await useCase.ExecuteAsync("owner@example.com", 30, "Europe/Stockholm", CancellationToken.None);

        await calendarClient.Received(1)
            .ListUpcomingEventsAsync("owner@example.com", FixedNow, expectedEnd, "Europe/Stockholm", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_HorizonOfOneDay_PassesOneDayWindow()
    {
        var expectedEnd = FixedNow.AddDays(1);
        var calendarClient = Substitute.For<ICalendarClient>();
        calendarClient
            .ListUpcomingEventsAsync("owner@example.com", FixedNow, expectedEnd, "Europe/Stockholm", Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CalendarEvent>());
        var useCase = new ListUpcomingEvents(calendarClient, new FixedTimeProvider(FixedNow));

        await useCase.ExecuteAsync("owner@example.com", 1, "Europe/Stockholm", CancellationToken.None);

        await calendarClient.Received(1)
            .ListUpcomingEventsAsync("owner@example.com", FixedNow, expectedEnd, "Europe/Stockholm", Arg.Any<CancellationToken>());
    }

    private static IReadOnlyList<CalendarEvent> AllDayEvent()
    {
        return
        [
            new CalendarEvent
            {
                Id = "evt-1",
                Summary = "National day",
                Location = null,
                Status = EventStatus.Confirmed,
                Created = DateTimeOffset.UtcNow,
                Start = new EventTime { Date = new DateOnly(2027, 1, 1), Time = null, TimeZone = null },
                End = new EventTime { Date = new DateOnly(2027, 1, 1), Time = null, TimeZone = null },
            }
        ];
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FixedTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return _utcNow;
        }
    }
}
