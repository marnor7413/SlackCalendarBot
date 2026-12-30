using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SlackCalendarBot.Application.Features.CreateCalendarEvent;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Domain.Events;
using Xunit;

namespace SlackCalendarBot.Application.Tests;

public sealed class CreateCalendarEventTests
{
    private const string Stockholm = "Europe/Stockholm";

    private static readonly DateTimeOffset FixedNow = new(2026, 12, 29, 14, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Execute_ValidEvent_CreatesEventAndReturnsIt()
    {
        var created = CreatedEvent();
        var calendarClient = Substitute.For<ICalendarClient>();
        calendarClient
            .CreateEventAsync(Arg.Any<string>(), Arg.Any<NewEvent>(), Arg.Any<CancellationToken>())
            .Returns(created);
        var useCase = new CreateCalendarEvent(calendarClient, new FixedTimeProvider(FixedNow));

        var result = await useCase.ExecuteAsync("Tea with the team", null, null, null, Start(), End(), "cal-1", Stockholm, CancellationToken.None);

        Assert.Same(created, result);
    }

    [Fact]
    public async Task Execute_ValidEvent_PassesNewEventWithResolvedFallbackTimeZone()
    {
        NewEvent? newEvent = null;
        var calendarClient = Substitute.For<ICalendarClient>();
        calendarClient
            .CreateEventAsync("cal-1", Arg.Any<NewEvent>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                newEvent = callInfo.ArgAt<NewEvent>(1);
                return CreatedEvent();
            });
        var useCase = new CreateCalendarEvent(calendarClient, new FixedTimeProvider(FixedNow));

        await useCase.ExecuteAsync("Tea with the team", "Bring cake", "Kantinen", Date(2027, 1, 15), Timeless(Date(2027, 1, 15)), Timeless(Date(2027, 1, 15)), "cal-1", Stockholm, CancellationToken.None);

        Assert.NotNull(newEvent);
        Assert.Equal("Tea with the team", newEvent!.Summary);
        Assert.Equal("Bring cake", newEvent.Description);
        Assert.Equal("Kantinen", newEvent.Location);
        Assert.Equal(Date(2027, 1, 15), newEvent.RegistrationDeadline);
        // Neither start nor end stated a time zone; the fallback zone must win.
        Assert.Equal(Stockholm, newEvent.TimeZone);
        await calendarClient.Received(1).CreateEventAsync("cal-1", Arg.Any<NewEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_BlankSummary_DoesNotCallClient()
    {
        var calendarClient = Substitute.For<ICalendarClient>();
        var useCase = new CreateCalendarEvent(calendarClient, new FixedTimeProvider(FixedNow));

        await Assert.ThrowsAsync<NewEventRejectedException>(async () => await useCase.ExecuteAsync("  ", null, null, null, Start(), End(), "cal-1", Stockholm, CancellationToken.None));

        await calendarClient.DidNotReceive().CreateEventAsync(Arg.Any<string>(), Arg.Any<NewEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_StartAlreadyInPast_DoesNotCallClient_CAL008()
    {
        var start = Timed(Date(2026, 12, 29), Time(9, 0), Stockholm); // 08:00 UTC, before FixedNow (winter time, UTC+1).
        var end = Timed(Date(2026, 12, 29), Time(10, 0), Stockholm);
        var calendarClient = Substitute.For<ICalendarClient>();
        var useCase = new CreateCalendarEvent(calendarClient, new FixedTimeProvider(FixedNow));

        await Assert.ThrowsAsync<NewEventRejectedException>(async () => await useCase.ExecuteAsync("Tea with the team", null, null, null, start, end, "cal-1", Stockholm, CancellationToken.None));

        await calendarClient.DidNotReceive().CreateEventAsync(Arg.Any<string>(), Arg.Any<NewEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_ApprovalRequired_PropagatesExceptionAndCallsClientOnce()
    {
        var calendarClient = Substitute.For<ICalendarClient>();
        calendarClient
            .CreateEventAsync(Arg.Any<string>(), Arg.Any<NewEvent>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new EventCreationRequiresApprovalException());
        var useCase = new CreateCalendarEvent(calendarClient, new FixedTimeProvider(FixedNow));

        await Assert.ThrowsAsync<EventCreationRequiresApprovalException>(async () => await useCase.ExecuteAsync("Tea with the team", null, null, null, Start(), End(), "cal-1", Stockholm, CancellationToken.None));

        await calendarClient.Received(1).CreateEventAsync(Arg.Any<string>(), Arg.Any<NewEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_OutcomeUnknown_PropagatesExceptionAndCallsClientOnce()
    {
        var calendarClient = Substitute.For<ICalendarClient>();
        calendarClient
            .CreateEventAsync(Arg.Any<string>(), Arg.Any<NewEvent>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new EventCreationOutcomeUnknownException());
        var useCase = new CreateCalendarEvent(calendarClient, new FixedTimeProvider(FixedNow));

        await Assert.ThrowsAsync<EventCreationOutcomeUnknownException>(async () => await useCase.ExecuteAsync("Tea with the team", null, null, null, Start(), End(), "cal-1", Stockholm, CancellationToken.None));

        await calendarClient.Received(1).CreateEventAsync(Arg.Any<string>(), Arg.Any<NewEvent>(), Arg.Any<CancellationToken>());
    }

    private static DateOnly Date(int year, int month, int day) => new(year, month, day);

    private static TimeOnly Time(int hour, int minute) => new(hour, minute);

    private static EventTime Start() => Timed(Date(2027, 1, 15), Time(9, 30), null);

    private static EventTime End() => Timed(Date(2027, 1, 15), Time(10, 30), null);

    private static EventTime Timed(DateOnly date, TimeOnly time, string? timeZone) => new() { Date = date, Time = time, TimeZone = timeZone };

    private static EventTime Timeless(DateOnly date) => new() { Date = date };

    private static CalendarEvent CreatedEvent() => new()
    {
        Id = "evt-2",
        Summary = "Tea with the team",
        Status = EventStatus.Confirmed,
        Created = DateTimeOffset.UtcNow,
        Start = new EventTime { Date = new DateOnly(2027, 1, 15), Time = new TimeOnly(9, 30), TimeZone = Stockholm },
        End = new EventTime { Date = new DateOnly(2027, 1, 15), Time = new TimeOnly(10, 30), TimeZone = Stockholm },
    };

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
