using Xunit;
using SlackCalendarBot.Infrastructure.Calendars;

namespace SlackCalendarBot.Infrastructure.Tests;

public sealed class CalendarOptionsTests
{
    [Fact]
    public void MissingRequiredKeys_AllKeysSet_FindsNoMissingKeys()
    {
        var options = FullySetOptions();

        var missing = options.MissingRequiredKeys();

        Assert.Empty(missing);
    }

    [Fact]
    public void MissingRequiredKeys_MissingEndpoint_ReportsEndpointKey()
    {
        var options = FullySetOptions() with { McpEndpoint = "" };

        var missing = options.MissingRequiredKeys();

        Assert.Equal([nameof(CalendarOptions.McpEndpoint)], missing);
    }

    [Fact]
    public void MissingRequiredKeys_AllKeysMissing_ReportsAllKeys()
    {
        var options = new CalendarOptions();

        var missing = options.MissingRequiredKeys();

        Assert.Equal(
            [
                nameof(CalendarOptions.ClientSecretPath),
                nameof(CalendarOptions.TokenStorePath),
                nameof(CalendarOptions.McpEndpoint)
            ], missing);
    }

    private static CalendarOptions FullySetOptions()
    {
        return new CalendarOptions
        {
            ClientSecretPath = "/home/owner/.slackcalendarbot/client_secret.json",
            TokenStorePath = "/home/owner/.slackcalendarbot/tokens",
            McpEndpoint = "https://calendarmcp.googleapis.com/mcp/v1"
        };
    }
}
