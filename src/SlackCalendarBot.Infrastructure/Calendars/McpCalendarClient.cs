using System.Globalization;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Util.Store;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Domain.Events;
using Calendar = SlackCalendarBot.Domain.Calendars.Calendar;

namespace SlackCalendarBot.Infrastructure.Calendars;

/// <summary>
/// Reads calendars and events from Google Calendar through the Calendar MCP server.
/// </summary>
public sealed class McpCalendarClient : ICalendarClient
{
    private const string ListCalendarsToolName = "list_calendars";
    private const string ListEventsToolName = "list_events";
    private const string EndUser = "calendar-owner";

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

    // Temporary until the create_event call is implemented (plan 0005, phase 3):
    // keeps the solution compiling while phase 2 is under review.
    public Task<CalendarEvent> CreateEventAsync(string calendarId, NewEvent newEvent, CancellationToken cancellationToken)
    {
        throw new NotImplementedException("The create_event call is not implemented yet (plan 0005, phase 3).");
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

    private async Task<string> CallToolAsync(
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
        var result = await client.CallToolAsync(toolName, arguments);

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
