using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Util.Store;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using SlackCalendarBot.Application.Ports;
using SlackCalendarBot.Domain.Calendars;

namespace SlackCalendarBot.Infrastructure.Calendars;

/// <summary>
/// Reads calendars from Google Calendar through the Calendar MCP server.
/// </summary>
public sealed class McpCalendarClient : ICalendarClient
{
    private const string ToolName = "list_calendars";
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
        var result = await client.CallToolAsync(ToolName, new Dictionary<string, object?>());

        if (result.IsError is true)
        {
            throw new InvalidOperationException(
                $"Google Calendar MCP reported an error: {FirstText(result) ?? "no error details were returned."}");
        }

        var text = FirstText(result);
        if (text is null)
        {
            throw new InvalidOperationException("Google Calendar MCP did not return any text in the list_calendars response.");
        }

        var calendars = CalendarListParser.Parse(text, _options.TimeZone);
        _logger.LogDebug("Listed {CalendarCount} calendars from Google Calendar", calendars.Count);
        return calendars;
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
