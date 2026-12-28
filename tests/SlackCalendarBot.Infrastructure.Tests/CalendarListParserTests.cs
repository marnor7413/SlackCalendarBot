using Xunit;
using SlackCalendarBot.Infrastructure.Calendars;

namespace SlackCalendarBot.Infrastructure.Tests;

public sealed class CalendarListParserTests
{
    [Fact]
    public void Parse_ValidJson_MapsIdNameDescriptionAndTimeZone()
    {
        var json = """
            {
              "calendars": [
                {
                  "id": "owner@example.com",
                  "summary": "My Calendar",
                  "description": "Work calendar",
                  "timeZone": "Europe/Stockholm"
                }
              ]
            }
            """;

        var calendars = CalendarListParser.Parse(json, "UTC");

        var calendar = Assert.Single(calendars);
        Assert.Equal("owner@example.com", calendar.Id);
        Assert.Equal("My Calendar", calendar.Name);
        Assert.Equal("Work calendar", calendar.Description);
        Assert.Equal("Europe/Stockholm", calendar.TimeZone);
    }

    [Fact]
    public void Parse_MissingDescription_MapsNullDescription()
    {
        var json = """
            { "calendars": [ { "id": "owner@example.com", "summary": "My Calendar", "timeZone": "Europe/Stockholm" } ] }
            """;

        var calendars = CalendarListParser.Parse(json, "UTC");

        Assert.Null(Assert.Single(calendars).Description);
    }

    [Fact]
    public void Parse_MissingTimeZone_FallsBackToDefaultTimeZone()
    {
        var json = """
            { "calendars": [ { "id": "owner@example.com", "summary": "My Calendar" } ] }
            """;

        var calendars = CalendarListParser.Parse(json, "Europe/Stockholm");

        Assert.Equal("Europe/Stockholm", Assert.Single(calendars).TimeZone);
    }

    [Fact]
    public void Parse_EntriesMissingIdOrSummary_AreSkipped()
    {
        var json = """
            {
              "calendars": [
                { "summary": "No id" },
                { "id": "owner@example.com" },
                { "id": "owner@example.com", "summary": "My Calendar", "timeZone": "Europe/Stockholm" }
              ]
            }
            """;

        var calendars = CalendarListParser.Parse(json, "UTC");

        var calendar = Assert.Single(calendars);
        Assert.Equal("owner@example.com", calendar.Id);
        Assert.Equal("My Calendar", calendar.Name);
    }

    [Fact]
    public void Parse_UnknownFields_AreIgnored()
    {
        var json = """
            {
              "calendars": [
                {
                  "kind": "calendar#calendarListEntry",
                  "etag": "abc123",
                  "id": "owner@example.com",
                  "summary": "My Calendar",
                  "description": "Work calendar",
                  "timeZone": "Europe/Stockholm",
                  "accessRole": "owner",
                  "defaultReminders": { "useDefault": true },
                  "selected": true,
                  "hidden": false
                }
              ]
            }
            """;

        var calendars = CalendarListParser.Parse(json, "UTC");

        var calendar = Assert.Single(calendars);
        Assert.Equal("owner@example.com", calendar.Id);
        Assert.Equal("My Calendar", calendar.Name);
        Assert.Equal("Work calendar", calendar.Description);
        Assert.Equal("Europe/Stockholm", calendar.TimeZone);
    }

    [Fact]
    public void Parse_ResponseWithoutCalendarsArray_Throws()
    {
        const string json = """
            { "nextPageToken": "abc123" }
            """;

        Assert.Throws<InvalidOperationException>(() => CalendarListParser.Parse(json, "UTC"));
    }

    [Fact]
    public void Parse_EmptyCalendarsArray_ReturnsEmptyList()
    {
        const string json = "{ \"calendars\": [] }";

        var calendars = CalendarListParser.Parse(json, "UTC");

        Assert.Empty(calendars);
    }

    [Fact]
    public void Parse_InvalidJson_Throws()
    {
        const string json = "not json at all";

        Assert.Throws<InvalidOperationException>(() => CalendarListParser.Parse(json, "UTC"));
    }
}
