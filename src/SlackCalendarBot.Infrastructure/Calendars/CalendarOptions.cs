namespace SlackCalendarBot.Infrastructure.Calendars;

/// <summary>
/// Settings for the Google Calendar client, bound from the 'Calendar' configuration section.
/// </summary>
public sealed record CalendarOptions
{
    public const string SectionName = "Calendar";

    /// <summary>Path to the Google client secret file (client_secret.json).</summary>
    public string ClientSecretPath { get; init; } = "";

    /// <summary>Directory where Google stores the OAuth token.</summary>
    public string TokenStorePath { get; init; } = "";

    /// <summary>Url of Google's Calendar MCP endpoint, e.g. https://calendarmcp.googleapis.com/mcp/v1.</summary>
    public string McpEndpoint { get; init; } = "";

    /// <summary>Fallback time zone used when a calendar does not declare its own.</summary>
    public string TimeZone { get; init; } = "Europe/Stockholm";

    /// <summary>
    /// Returns the names of the configuration keys that must be set before the client can be used.
    /// </summary>
    public IReadOnlyList<string> MissingRequiredKeys()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(ClientSecretPath)) missing.Add(nameof(ClientSecretPath));
        if (string.IsNullOrWhiteSpace(TokenStorePath)) missing.Add(nameof(TokenStorePath));
        if (string.IsNullOrWhiteSpace(McpEndpoint)) missing.Add(nameof(McpEndpoint));
        return missing;
    }
}
