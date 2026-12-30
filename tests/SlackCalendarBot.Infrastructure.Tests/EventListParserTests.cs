using Xunit;
using SlackCalendarBot.Domain.Events;
using SlackCalendarBot.Infrastructure.Calendars;

namespace SlackCalendarBot.Infrastructure.Tests;

public sealed class EventListParserTests
{
    [Fact]
    public void Parse_AllDayEvent_MapsDateOnlyWithoutTimeOrTimeZone()
    {
        var json = """
            {
              "events": [
                {
                  "id": "evt-all-day",
                  "summary": "National day",
                  "start": { "date": "2027-01-01" },
                  "end": { "date": "2027-01-02" }
                }
              ]
            }
            """;

        var events = EventListParser.Parse(json, "Europe/Stockholm");

        var calendarEvent = Assert.Single(events);
        Assert.Equal("evt-all-day", calendarEvent.Id);
        Assert.Equal("National day", calendarEvent.Summary);
        Assert.Equal(new DateOnly(2027, 1, 1), calendarEvent.Start.Date);
        Assert.Null(calendarEvent.Start.Time);
        Assert.Null(calendarEvent.Start.TimeZone);
        Assert.Equal(new DateOnly(2027, 1, 2), calendarEvent.End.Date);
    }

    [Fact]
    public void Parse_TimedEventWithOffset_MapsLocalDateTimeAndEntryTimeZone()
    {
        var json = """
            {
              "events": [
                {
                  "id": "evt-1",
                  "summary": "Standup",
                  "start": { "dateTime": "2027-01-05T09:30:00+01:00", "timeZone": "Europe/Stockholm" },
                  "end": { "dateTime": "2027-01-05T10:00:00+01:00", "timeZone": "Europe/Stockholm" }
                }
              ]
            }
            """;

        var events = EventListParser.Parse(json, "UTC");

        var calendarEvent = Assert.Single(events);
        Assert.Equal(new DateOnly(2027, 1, 5), calendarEvent.Start.Date);
        Assert.Equal(new TimeOnly(9, 30, 0), calendarEvent.Start.Time);
        Assert.Equal("Europe/Stockholm", calendarEvent.Start.TimeZone);
        Assert.Equal(new DateOnly(2027, 1, 5), calendarEvent.End.Date);
        Assert.Equal(new TimeOnly(10, 0, 0), calendarEvent.End.Time);
        Assert.Equal("Europe/Stockholm", calendarEvent.End.TimeZone);
    }

    [Fact]
    public void Parse_EntryWithDeadlineLine_MapsRegistrationDeadline_CAL011()
    {
        var json = """
            {
              "events": [
                {
                  "id": "evt-1",
                  "summary": "Tea with the team",
                  "description": "Bring cake\nAnmälan senast 2027-01-20",
                  "start": { "date": "2027-01-05" },
                  "end": { "date": "2027-01-05" }
                }
              ]
            }
            """;

        var calendarEvent = Assert.Single(EventListParser.Parse(json, "UTC"));

        Assert.Equal(new DateOnly(2027, 1, 20), calendarEvent.RegistrationDeadline);
    }

    [Fact]
    public void Parse_EntryWithoutDeadlineLine_HasNoRegistrationDeadline_CAL011()
    {
        var json = """
            {
              "events": [
                {
                  "id": "evt-1",
                  "summary": "Tea with the team",
                  "description": "Bring cake",
                  "start": { "date": "2027-01-05" },
                  "end": { "date": "2027-01-05" }
                }
              ]
            }
            """;

        var calendarEvent = Assert.Single(EventListParser.Parse(json, "UTC"));

        Assert.Null(calendarEvent.RegistrationDeadline);
    }

    [Fact]
    public void Parse_EntryWithMalformedDeadlineLine_HasNoRegistrationDeadline_CAL011()
    {
        var json = """
            {
              "events": [
                {
                  "id": "evt-1",
                  "summary": "Tea with the team",
                  "description": "Anmälan senast nästa måndag",
                  "start": { "date": "2027-01-05" },
                  "end": { "date": "2027-01-05" }
                }
              ]
            }
            """;

        var calendarEvent = Assert.Single(EventListParser.Parse(json, "UTC"));

        Assert.Null(calendarEvent.RegistrationDeadline);
    }

    [Fact]
    public void Parse_TimedEventWithoutOffsetOrTimeZone_FallsBackToDefaultTimeZone()
    {
        var json = """
            {
              "events": [
                {
                  "id": "evt-1",
                  "summary": "Review",
                  "start": { "dateTime": "2027-01-05T14:00:00" },
                  "end": { "dateTime": "2027-01-05T15:00:00" }
                }
              ]
            }
            """;

        var events = EventListParser.Parse(json, "Asia/Tokyo");

        var calendarEvent = Assert.Single(events);
        Assert.Equal(new DateOnly(2027, 1, 5), calendarEvent.Start.Date);
        Assert.Equal(new TimeOnly(14, 0, 0), calendarEvent.Start.Time);
        Assert.Equal("Asia/Tokyo", calendarEvent.Start.TimeZone);
    }

    [Fact]
    public void Parse_TimedEventWithEmptyTimeZone_FallsBackToDefaultTimeZone()
    {
        var json = """
            {
              "events": [
                {
                  "id": "evt-1",
                  "summary": "Review",
                  "start": { "dateTime": "2027-01-05T14:00:00", "timeZone": "" },
                  "end": { "dateTime": "2027-01-05T15:00:00", "timeZone": "" }
                }
              ]
            }
            """;

        var events = EventListParser.Parse(json, "Europe/Stockholm");

        Assert.Equal("Europe/Stockholm", Assert.Single(events).Start.TimeZone);
    }

    [Fact]
    public void Parse_MissingStatus_MapsConfirmed()
    {
        var json = """
            {
              "events": [
                {
                  "id": "evt-1",
                  "summary": "Unscheduled",
                  "start": { "date": "2027-01-01" },
                  "end": { "date": "2027-01-01" }
                }
              ]
            }
            """;

        var events = EventListParser.Parse(json, "UTC");

        Assert.Equal(EventStatus.Confirmed, Assert.Single(events).Status);
    }

    [Theory]
    [InlineData("tentative", EventStatus.Tentative)]
    [InlineData("cancelled", EventStatus.Cancelled)]
    public void Parse_ExplicitStatus_MapsToMatchingStatus(string jsonStatus, EventStatus expected)
    {
        const string template = """
            {
              "events": [
                {
                  "id": "evt-1",
                  "summary": "Meeting",
                  "status": "STATUS_PLACEHOLDER",
                  "start": { "date": "2027-01-01" },
                  "end": { "date": "2027-01-01" }
                }
              ]
            }
            """;

        var json = template.Replace("STATUS_PLACEHOLDER", jsonStatus);
        var events = EventListParser.Parse(json, "UTC");

        Assert.Equal(expected, Assert.Single(events).Status);
    }

    [Fact]
    public void Parse_UnknownStatus_SkipsEntry()
    {
        var json = """
            {
              "events": [
                {
                  "id": "evt-1",
                  "summary": "Bogus",
                  "status": "maybe",
                  "start": { "date": "2027-01-01" },
                  "end": { "date": "2027-01-01" }
                }
              ]
            }
            """;

        var events = EventListParser.Parse(json, "UTC");

        Assert.Empty(events);
    }

    [Fact]
    public void Parse_EntryMissingIdOrSummary_IsSkipped()
    {
        var json = """
            {
              "events": [
                { "summary": "No id", "start": { "date": "2027-01-01" }, "end": { "date": "2027-01-01" } },
                { "id": "evt-1" },
                {
                  "id": "evt-2",
                  "summary": "Good",
                  "start": { "date": "2027-01-01" },
                  "end": { "date": "2027-01-01" }
                }
              ]
            }
            """;

        var events = EventListParser.Parse(json, "UTC");

        Assert.Equal("evt-2", Assert.Single(events).Id);
    }

    [Fact]
    public void Parse_EntryWithUnmappableTime_IsSkipped()
    {
        var json = """
            {
              "events": [
                { "id": "evt-1", "summary": "No start", "end": { "date": "2027-01-01" } },
                {
                  "id": "evt-2",
                  "summary": "Bad date",
                  "start": { "date": "2027-02-30" },
                  "end": { "date": "2027-01-01" }
                },
                {
                  "id": "evt-3",
                  "summary": "Good",
                  "start": { "date": "2027-01-01" },
                  "end": { "date": "2027-01-01" }
                }
              ]
            }
            """;

        var events = EventListParser.Parse(json, "UTC");

        Assert.Equal("evt-3", Assert.Single(events).Id);
    }

    [Fact]
    public void Parse_ResponseWithoutEventsArray_Throws()
    {
        const string json = """
            { "nextPageToken": "abc123" }
            """;

        Assert.Throws<InvalidOperationException>(() => EventListParser.Parse(json, "UTC"));
    }

    [Fact]
    public void Parse_EmptyEventsArray_ReturnsEmptyList()
    {
        const string json = "{ \"events\": [] }";

        var events = EventListParser.Parse(json, "UTC");

        Assert.Empty(events);
    }

    [Fact]
    public void Parse_InvalidJson_Throws()
    {
        const string json = "not json at all";

        Assert.Throws<InvalidOperationException>(() => EventListParser.Parse(json, "UTC"));
    }
}
