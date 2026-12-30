using System.Globalization;
using System.Net.Sockets;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Util.Store;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Domain.Events;
using Calendar = SlackCalendarBot.Domain.Calendars.Calendar;

namespace SlackCalendarBot.Infrastructure.Calendars;

/// <summary>
/// Reads calendars and events from, and creates events in, Google Calendar through the Calendar MCP server.
/// </summary>
public class McpCalendarClient : ICalendarClient
{
    private const string ListCalendarsToolName = "list_calendars";
    private const string ListEventsToolName = "list_events";
    private const string CreateEventToolName = "create_event";
    private const string EndUser = "calendar-owner";

    /// <summary>
    /// How long CreateEventAsync waits for the create_event response. The call is not idempotent,
    /// so when the timeout fires the outcome is unknown and the call must not be retried.
    /// </summary>
    private static readonly TimeSpan CreateEventTimeout = TimeSpan.FromSeconds(30);

    private static readonly string[] Scopes =
    [
        "https://www.googleapis.com/auth/calendar.events",
        "https://www.googleapis.com/auth/calendar.calendarlist.readonly"
    ];

    private readonly CalendarOptions _options;
    private readonly ILogger<McpCalendarClient> _logger;

    public McpCalendarClient(IOptions<CalendarOptions> options, ILogger<McpCalendarClient> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<Calendar>> ListCalendarsAsync(CancellationToken cancellationToken)
    {
        var text = await CallToolAsync(ListCalendarsToolName, new Dictionary<string, object?>(), cancellationToken);
        var calendars = CalendarListParser.Parse(text, _options.TimeZone);
        _logger.LogDebug("Listed {CalendarCount} calendars from Google Calendar", calendars.Count);
        return calendars;
    }

    public async Task<CalendarEvent> CreateEventAsync(string calendarId, NewEvent newEvent, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(CreateEventTimeout);

        string text;
        try
        {
            text = await CallToolAsync(CreateEventToolName, BuildCreateEventArguments(calendarId, newEvent), timeout.Token);
        }
        catch (MissingRequiredClientCapabilityException ex)
        {
            // The service's error code -32021 means a person must approve the event before it is created.
            throw new EventCreationRequiresApprovalException(ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Our timeout fired, not the caller's cancellation: the request may already have reached Google.
            throw new EventCreationOutcomeUnknownException(ex);
        }
        catch (HttpRequestException ex)
        {
            throw new EventCreationOutcomeUnknownException(ex);
        }
        catch (SocketException ex)
        {
            throw new EventCreationOutcomeUnknownException(ex);
        }

        var calendarEvent = EventCreationParser.Parse(text, newEvent.TimeZone);
        _logger.LogDebug("Created calendar event {EventId}", calendarEvent.Id);
        return calendarEvent;
    }

    /// <summary>
    /// Builds the create_event arguments as the tool expects them: the event's local times for timed events
    /// (never converted through UTC, so daylight saving time cannot shift them) and date-only bounds for
    /// all-day events, whose exclusive end is the day after the last day.
    /// </summary>
    private static IReadOnlyDictionary<string, object?> BuildCreateEventArguments(string calendarId, NewEvent newEvent)
    {
        var arguments = new Dictionary<string, object?>
        {
            ["calendarId"] = calendarId,
            ["summary"] = newEvent.Summary,
            ["allDay"] = newEvent.AllDay,
            ["timeZone"] = newEvent.TimeZone,
            ["notificationLevel"] = "NONE"
        };

        // CAL-011: the deadline is stored on the calendar as a description line, appended to any existing text.
        if (newEvent.RegistrationDeadline is { } deadline)
        {
            var deadlineLine = $"Anmälan senast {deadline:yyyy-MM-dd}";
            arguments["description"] = newEvent.Description is { } description
                ? $"{description}\n{deadlineLine}"
                : deadlineLine;
        }
        else if (newEvent.Description is { } description)
        {
            arguments["description"] = description;
        }

        if (newEvent.Location is { } location)
        {
            arguments["location"] = location;
        }

        if (newEvent.AllDay)
        {
            arguments["startTime"] = newEvent.Start.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            arguments["endTime"] = newEvent.End.Date.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        else
        {
            arguments["startTime"] = ToToolTimeString(newEvent.Start);
            arguments["endTime"] = ToToolTimeString(newEvent.End);
        }

        return arguments;
    }

    /// <summary>Formats the event's local time the way the create_event tool expects it, with no UTC offset and no 'Z'.</summary>
    private static string ToToolTimeString(EventTime time)
    {
        // NewEvent rejects a mixed all-day/timed pair, so a timed event always has a time here.
        var local = time.Date.ToDateTime(time.Time!.Value);
        return local.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
    }

    public async Task<IReadOnlyList<CalendarEvent>> ListUpcomingEventsAsync(
        string calendarId,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        string timeZone,
        CancellationToken cancellationToken)
    {
        var arguments = new Dictionary<string, object?>
        {
            ["calendarId"] = calendarId,
            ["startTime"] = ToLocalTimeString(startUtc, timeZone),
            ["endTime"] = ToLocalTimeString(endUtc, timeZone),
            ["timeZone"] = timeZone,
        };

        var text = await CallToolAsync(ListEventsToolName, arguments, cancellationToken);
        var events = EventListParser.Parse(text, timeZone);
        _logger.LogDebug("Listed {EventCount} events from Google Calendar", events.Count);
        return events;
    }

    /// <summary>
    /// Makes one call to the Calendar MCP server and returns the first text of the response.
    /// Kept virtual so tests can substitute the whole call without touching OAuth, the network or the SDK.
    /// </summary>
    protected internal virtual async Task<string> CallToolAsync(
        string toolName,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken cancellationToken)
    {
        var accessToken = await GetAccessTokenAsync();

        var transportOptions = new HttpClientTransportOptions
        {
            Endpoint = new Uri(_options.McpEndpoint),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string>
            {
                ["Authorization"] = $"Bearer {accessToken}"
            }
        };

        await using var client = await McpClient.CreateAsync(new HttpClientTransport(transportOptions));
        var result = await client.CallToolAsync(toolName, arguments, cancellationToken: cancellationToken);

        if (result.IsError is true)
        {
            throw new InvalidOperationException(
                $"Google Calendar MCP reported an error: {FirstText(result) ?? "no error details were returned."}");
        }

        var text = FirstText(result);
        if (text is null)
        {
            throw new InvalidOperationException($"Google Calendar MCP did not return any text in the {toolName} response.");
        }

        return text;
    }

    /// <summary>
    /// Expresses a UTC instant as a local date-time string in the given IANA time zone, as the list_events tool expects.
    /// </summary>
    private static string ToLocalTimeString(DateTimeOffset utc, string ianaTimeZone)
    {
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(ianaTimeZone);
            return TimeZoneInfo.ConvertTime(utc, zone).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }
        catch (InvalidTimeZoneException ex)
        {
            throw new InvalidOperationException($"The time zone '{ianaTimeZone}' is not a known IANA time zone.", ex);
        }
    }

    private async Task<string> GetAccessTokenAsync()
    {
        var credential = await AuthorizeAsync();
        return await credential.GetAccessTokenForRequestAsync();
    }

    private async Task<UserCredential> AuthorizeAsync()
    {
        var secrets = await LoadClientSecrets();

        return await GoogleWebAuthorizationBroker.AuthorizeAsync(
            new GoogleAuthorizationCodeFlow.Initializer { ClientSecrets = secrets.Secrets },
            Scopes,
            EndUser,
            usePkce: true,
            CancellationToken.None,
            new FileDataStore(_options.TokenStorePath, fullPath: true));
    }

    /// <summary>
    /// Reads the client secret file, reporting the configuration key rather than the path when it is missing.
    /// </summary>
    private async Task<GoogleClientSecrets> LoadClientSecrets()
    {
        try
        {
            using var stream = File.OpenRead(_options.ClientSecretPath);
            return await GoogleClientSecrets.FromStreamAsync(stream);
        }
        catch (IOException)
        {
            throw new InvalidOperationException(
                "The Google client secret file could not be read. Set 'Calendar:ClientSecretPath' to the path of your client secret file.");
        }
    }

    private static string? FirstText(CallToolResult result)
    {
        return result.Content.OfType<TextContentBlock>().Select(block => block.Text).FirstOrDefault();
    }
}
