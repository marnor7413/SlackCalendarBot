using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Domain.Events;
using SlackCalendarBot.Infrastructure.Calendars;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests;

public sealed class McpCalendarClientCreateEventTests
{
    private const string CalendarId = "cal-1";
    private const string Stockholm = "Europe/Stockholm";

    private const string ResponseJson = """
        {
          "id": "evt-42",
          "summary": "Tea with the team",
          "description": "Bring cake",
          "location": "Kantinen",
          "start": { "dateTime": "2027-07-15T10:00:00+02:00", "timeZone": "Europe/Stockholm" },
          "end": { "dateTime": "2027-07-15T11:00:00+02:00", "timeZone": "Europe/Stockholm" }
        }
        """;

    private static readonly DateTimeOffset FixedNow = new(2026, 12, 29, 14, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateEventAsync_TimedEventInSummerTime_SendsLocalTimesAndTimeZone()
    {
        var arguments = await CreateAndCapture(Client(), TimedEvent(new DateOnly(2027, 7, 15)));

        Assert.Equal(CalendarId, GetStringArgument(arguments, "calendarId"));
        Assert.Equal("Tea with the team", GetStringArgument(arguments, "summary"));
        Assert.Equal("Bring cake", GetStringArgument(arguments, "description"));
        Assert.Equal("Kantinen", GetStringArgument(arguments, "location"));
        Assert.False(GetBoolArgument(arguments, "allDay"));
        Assert.Equal(Stockholm, GetStringArgument(arguments, "timeZone"));
        Assert.Equal("2027-07-15T10:00:00", GetStringArgument(arguments, "startTime"));
        Assert.Equal("2027-07-15T11:00:00", GetStringArgument(arguments, "endTime"));
        Assert.Equal("NONE", GetStringArgument(arguments, "notificationLevel"));
        Assert.DoesNotContain("attendees", arguments.Keys);
        Assert.DoesNotContain("attendeeEmails", arguments.Keys);
    }

    [Fact]
    public async Task CreateEventAsync_TimedEventInWinterTime_SendsLocalTimesAndTimeZone()
    {
        var arguments = await CreateAndCapture(Client(), TimedEvent(new DateOnly(2027, 1, 15)));

        Assert.False(GetBoolArgument(arguments, "allDay"));
        Assert.Equal(Stockholm, GetStringArgument(arguments, "timeZone"));
        Assert.Equal("2027-01-15T10:00:00", GetStringArgument(arguments, "startTime"));
        Assert.Equal("2027-01-15T11:00:00", GetStringArgument(arguments, "endTime"));
    }

    [Fact]
    public async Task CreateEventAsync_EventWithoutDescriptionOrLocation_SendsNoOptionalArguments()
    {
        var arguments = await CreateAndCapture(Client(), TimedEventWithoutDetail(new DateOnly(2027, 7, 15)));

        Assert.DoesNotContain("description", arguments.Keys);
        Assert.DoesNotContain("location", arguments.Keys);
    }

    [Fact]
    public async Task CreateEventAsync_RegistrationDeadlineWithExistingDescription_AppendsDeadlineLine_CAL011()
    {
        var arguments = await CreateAndCapture(Client(), TimedEvent(new DateOnly(2027, 7, 15), new DateOnly(2027, 7, 1)));

        Assert.Equal("Bring cake\nAnmälan senast 2027-07-01", GetStringArgument(arguments, "description"));
    }

    [Fact]
    public async Task CreateEventAsync_RegistrationDeadlineWithoutDescription_SetsDescriptionLine_CAL011()
    {
        var arguments = await CreateAndCapture(Client(), TimedEventWithoutDetail(new DateOnly(2027, 7, 15), new DateOnly(2027, 7, 1)));

        Assert.Equal("Anmälan senast 2027-07-01", GetStringArgument(arguments, "description"));
    }

    [Fact]
    public async Task CreateEventAsync_OneDayAllDayEvent_SendsDateOnlyBoundsWithExclusiveEnd()
    {
        var arguments = await CreateAndCapture(Client(), AllDayEvent(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 1)));

        Assert.True(GetBoolArgument(arguments, "allDay"));
        Assert.Equal(Stockholm, GetStringArgument(arguments, "timeZone"));
        Assert.Equal("2027-01-01", GetStringArgument(arguments, "startTime"));
        Assert.Equal("2027-01-02", GetStringArgument(arguments, "endTime"));
        Assert.DoesNotContain("attendees", arguments.Keys);
        Assert.DoesNotContain("attendeeEmails", arguments.Keys);
    }

    [Fact]
    public async Task CreateEventAsync_MultiDayAllDayEvent_SendsFirstDayAndDayAfterLastDay()
    {
        var arguments = await CreateAndCapture(Client(), AllDayEvent(new DateOnly(2027, 7, 5), new DateOnly(2027, 7, 7)));

        Assert.True(GetBoolArgument(arguments, "allDay"));
        Assert.Equal("2027-07-05", GetStringArgument(arguments, "startTime"));
        Assert.Equal("2027-07-08", GetStringArgument(arguments, "endTime"));
    }

    [Fact]
    public async Task CreateEventAsync_ValidResponse_ReturnsCreatedEvent()
    {
        var client = Client();
        RespondWith(client);

        var created = await client.CreateEventAsync(CalendarId, TimedEvent(new DateOnly(2027, 7, 15)), CancellationToken.None);

        Assert.Equal("evt-42", created.Id);
        Assert.Equal("Tea with the team", created.Summary);
        Assert.Equal("Bring cake", created.Description);
        Assert.Equal("Kantinen", created.Location);
        Assert.Equal(EventStatus.Confirmed, created.Status);
        Assert.Equal(new TimeOnly(10, 0), created.Start.Time);
        Assert.Equal(Stockholm, created.Start.TimeZone);
        Assert.Equal(new TimeOnly(11, 0), created.End.Time);
    }

    [Fact]
    public async Task CreateEventAsync_TimeLimitExceeded_ThrowsOutcomeUnknownAndCallsCreateEventExactlyOnce()
    {
        var client = Client();
        FailWith(client, new OperationCanceledException());

        await Assert.ThrowsAsync<EventCreationOutcomeUnknownException>(
            async () => await client.CreateEventAsync(CalendarId, TimedEvent(new DateOnly(2027, 7, 15)), CancellationToken.None));

        await client.Received(1).CallToolAsync("create_event", Arg.Any<IReadOnlyDictionary<string, object?>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateEventAsync_CallerCancels_PropagatesCancellationUnwrapped()
    {
        var client = Client();
        using var caller = new CancellationTokenSource();
        caller.Cancel();
        FailWith(client, new OperationCanceledException(caller.Token));

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await client.CreateEventAsync(CalendarId, TimedEvent(new DateOnly(2027, 7, 15)), caller.Token));
    }

    [Fact]
    public async Task CreateEventAsync_PersonMustApprove_ThrowsApprovalRequired()
    {
        var client = Client();
        FailWith(client, new ModelContextProtocol.MissingRequiredClientCapabilityException(new ClientCapabilities()));

        await Assert.ThrowsAsync<EventCreationRequiresApprovalException>(
            async () => await client.CreateEventAsync(CalendarId, TimedEvent(new DateOnly(2027, 7, 15)), CancellationToken.None));

        await client.Received(1).CallToolAsync("create_event", Arg.Any<IReadOnlyDictionary<string, object?>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateEventAsync_ConnectionLost_ThrowsOutcomeUnknown()
    {
        var client = Client();
        FailWith(client, new HttpRequestException("The connection to the calendar MCP server was lost."));

        await Assert.ThrowsAsync<EventCreationOutcomeUnknownException>(
            async () => await client.CreateEventAsync(CalendarId, TimedEvent(new DateOnly(2027, 7, 15)), CancellationToken.None));
    }

    [Fact]
    public async Task CreateEventAsync_SocketDrops_ThrowsOutcomeUnknown()
    {
        var client = Client();
        FailWith(client, new SocketException(104));

        await Assert.ThrowsAsync<EventCreationOutcomeUnknownException>(
            async () => await client.CreateEventAsync(CalendarId, TimedEvent(new DateOnly(2027, 7, 15)), CancellationToken.None));
    }

    private static McpCalendarClient Client()
        => Substitute.ForPartsOf<McpCalendarClient>(Options.Create(new CalendarOptions()), NullLogger<McpCalendarClient>.Instance);

    private static void RespondWith(McpCalendarClient client)
        => client.CallToolAsync(Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, object?>>(), Arg.Any<CancellationToken>())
                 .Returns(ResponseJson);

    private static void FailWith(McpCalendarClient client, Exception exception)
        => client.CallToolAsync(Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, object?>>(), Arg.Any<CancellationToken>())
                 .ThrowsAsync(exception);

    private static async Task<Dictionary<string, object?>> CreateAndCapture(McpCalendarClient client, NewEvent newEvent)
    {
        IReadOnlyDictionary<string, object?>? captured = null;
        client.CallToolAsync(Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, object?>>(), Arg.Any<CancellationToken>())
              .Returns(callInfo =>
              {
                  captured = callInfo.ArgAt<IReadOnlyDictionary<string, object?>>(1);
                  return ResponseJson;
              });

        await client.CreateEventAsync(CalendarId, newEvent, CancellationToken.None);

        if (captured is null)
        {
            throw new InvalidOperationException("The create_event call did not run, so there is nothing left to inspect.");
        }

        return new Dictionary<string, object?>(captured);
    }

    private static string GetStringArgument(Dictionary<string, object?> arguments, string name)
        => Assert.IsType<string>(arguments[name]);

    private static bool GetBoolArgument(Dictionary<string, object?> arguments, string name)
        => Assert.IsType<bool>(arguments[name]);

    private static NewEvent TimedEvent(DateOnly date, DateOnly? registrationDeadline = null)
        => NewEvent.Create("Tea with the team", "Bring cake", "Kantinen", registrationDeadline,
            new EventTime { Date = date, Time = new TimeOnly(10, 0) },
            new EventTime { Date = date, Time = new TimeOnly(11, 0) },
            Stockholm, FixedNow);

    private static NewEvent TimedEventWithoutDetail(DateOnly date, DateOnly? registrationDeadline = null)
        => NewEvent.Create("Tea with the team", null, null, registrationDeadline,
            new EventTime { Date = date, Time = new TimeOnly(10, 0) },
            new EventTime { Date = date, Time = new TimeOnly(11, 0) },
            Stockholm, FixedNow);

    private static NewEvent AllDayEvent(DateOnly start, DateOnly end)
        => NewEvent.Create("Company offsite", null, null, null,
            new EventTime { Date = start },
            new EventTime { Date = end },
            Stockholm, FixedNow);
}
