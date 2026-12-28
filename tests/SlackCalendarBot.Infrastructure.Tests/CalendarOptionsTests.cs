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
    public void MissingRequiredKeys_CalendarIdNotSet_ReportsCalendarIdKey()
    {
        var options = FullySetOptions() with { CalendarId = "" };

        var missing = options.MissingRequiredKeys();

        Assert.Equal([nameof(CalendarOptions.CalendarId)], missing);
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
                nameof(CalendarOptions.McpEndpoint),
                nameof(CalendarOptions.CalendarId)
            ], missing);
    }

    [Fact]
    public void DaysAheadIsValid_Default_Value_IsValid()
    {
        var options = FullySetOptions();

        Assert.True(options.DaysAheadIsValid);
    }

    [Fact]
    public void DaysAheadIsValid_Zero_IsInvalid()
    {
        var options = FullySetOptions() with { DaysAhead = 0 };

        Assert.False(options.DaysAheadIsValid);
    }

    private static CalendarOptions FullySetOptions()
    {
        return new CalendarOptions
        {
            ClientSecretPath = "/home/owner/.slackcalendarbot/client_secret.json",
            TokenStorePath = "/home/owner/.slackcalendarbot/tokens",
            McpEndpoint = "https://calendarmcp.googleapis.com/mcp/v1",
            CalendarId = "marnor.onegroup@gmail.com"
        };
    }
}
