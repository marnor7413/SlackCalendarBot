using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Util.Store;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

// 1. Logga in med din sparade refresh token
var folder = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
    ".slackcalendarbot");

using var stream = File.OpenRead(Path.Combine(folder, "client_secret.json"));
var secrets = await GoogleClientSecrets.FromStreamAsync(stream);

string[] scopes =
[
    "https://www.googleapis.com/auth/calendar.events",
    "https://www.googleapis.com/auth/calendar.calendarlist.readonly"
];

var credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
    new GoogleAuthorizationCodeFlow.Initializer { ClientSecrets = secrets.Secrets },
    scopes,
    "calendar-owner",
    usePkce: true,
    CancellationToken.None,
    new FileDataStore(Path.Combine(folder, "tokens"), fullPath: true));

// 2. Hämta en access token
var accessToken = await credential.GetAccessTokenForRequestAsync();

// 3. Anslut till Googles MCP-server
await using var client = await McpClient.CreateAsync(
    new HttpClientTransport(new HttpClientTransportOptions
    {
        Endpoint = new Uri("https://calendarmcp.googleapis.com/mcp/v1"),
        TransportMode = HttpTransportMode.StreamableHttp,
        AdditionalHeaders = new Dictionary<string, string>
        {
            ["Authorization"] = $"Bearer {accessToken}"
        }
    }));

// 4. Be om kalenderlistan och skriv ut svaret
var result = await client.CallToolAsync(
    "list_calendars",
    new Dictionary<string, object?>());

Console.WriteLine($"Fel: {result.IsError is true}");
foreach (var block in result.Content.OfType<TextContentBlock>())
    Console.WriteLine(block.Text);

return 0;
