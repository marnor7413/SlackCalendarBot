using Xunit;
using SlackCalendarBot.Domain.Events;
using SlackCalendarBot.Infrastructure.Calendars;

namespace SlackCalendarBot.Infrastructure.Tests;

public sealed class EventCreationParserTests
{
    [Fact]
    public void Parse_AllDayEvent_MapsDateOnlyWithoutTimeOrTimeZone()
    {
        var json = """
            {
              "id": "evt-all-day",
              "summary": "National day",
              "start": { "date": "2027-01-01" },
              "end": { "date": "2027-01-02" }
            }
            """;

        var calendarEvent = EventCreationParser.Parse(json, "Europe/Stockholm");

        Assert.Equal("evt-all-day", calendarEvent.Id);
        Assert.Equal("National day", calendarEvent.Summary);
        Assert.Equal(new DateOnly(2027, 1, 1), calendarEvent.Start.Date);
        Assert.Null(calendarEvent.Start.Time);
        Assert.Null(calendarEvent.Start.TimeZone);
        Assert.Equal(new DateOnly(2027, 1, 2), calendarEvent.End.Date);
    }

    [Fact]
    public void Parse_TimedEvent_MapsLocalTimeAndAllOptionalFields()
    {
        var json = """
            {
              "id": "evt-1",
              "summary": "Standup",
              "description": "Bring notes",
              "location": "Meeting room",
              "start": { "dateTime": "2027-01-05T09:30:00+01:00", "timeZone": "Europe/Stockholm" },
              "end": { "dateTime": "2027-01-05T10:00:00+01:00", "timeZone": "Europe/Stockholm" }
            }
            """;

        var calendarEvent = EventCreationParser.Parse(json, "UTC");

        Assert.Equal("evt-1", calendarEvent.Id);
        Assert.Equal("Standup", calendarEvent.Summary);
        Assert.Equal("Bring notes", calendarEvent.Description);
        Assert.Equal("Meeting room", calendarEvent.Location);
        Assert.Equal(new DateOnly(2027, 1, 5), calendarEvent.Start.Date);
        Assert.Equal(new TimeOnly(9, 30, 0), calendarEvent.Start.Time);
        Assert.Equal("Europe/Stockholm", calendarEvent.Start.TimeZone);
        Assert.Equal(new DateOnly(2027, 1, 5), calendarEvent.End.Date);
        Assert.Equal(new TimeOnly(10, 0, 0), calendarEvent.End.Time);
    }

    [Fact]
    public void Parse_DescriptionWithDeadlineLine_MapsRegistrationDeadline_CAL011()
    {
        var json = """
            {
              "id": "evt-1",
              "summary": "Tea with the team",
              "description": "Bring cake\nAnmälan senast 2027-01-20",
              "start": { "date": "2027-01-05" },
              "end": { "date": "2027-01-05" }
            }
            """;

        var calendarEvent = EventCreationParser.Parse(json, "UTC");

        Assert.Equal(new DateOnly(2027, 1, 20), calendarEvent.RegistrationDeadline);
    }

    [Fact]
    public void Parse_DescriptionWithoutDeadlineLine_HasNoRegistrationDeadline_CAL011()
    {
        var json = """
            {
              "id": "evt-1",
              "summary": "Tea with the team",
              "description": "Bring cake",
              "start": { "date": "2027-01-05" },
              "end": { "date": "2027-01-05" }
            }
            """;

        var calendarEvent = EventCreationParser.Parse(json, "UTC");

        Assert.Null(calendarEvent.RegistrationDeadline);
    }

    [Fact]
    public void Parse_MalformedDeadlineLine_HasNoRegistrationDeadline_CAL011()
    {
        var json = """
            {
              "id": "evt-1",
              "summary": "Tea with the team",
              "description": "Anmälan senast nästa måndag",
              "start": { "date": "2027-01-05" },
              "end": { "date": "2027-01-05" }
            }
            """;

        var calendarEvent = EventCreationParser.Parse(json, "UTC");

        Assert.Null(calendarEvent.RegistrationDeadline);
    }

    [Fact]
    public void Parse_TimedEventWithoutOffsetOrTimeZone_FallsBackToDefaultTimeZone()
    {
        var json = """
            {
              "id": "evt-1",
              "summary": "Review",
              "start": { "dateTime": "2027-01-05T14:00:00" },
              "end": { "dateTime": "2027-01-05T15:00:00" }
            }
            """;

        var calendarEvent = EventCreationParser.Parse(json, "Asia/Tokyo");

        Assert.Equal(new TimeOnly(14, 0, 0), calendarEvent.Start.Time);
        Assert.Equal("Asia/Tokyo", calendarEvent.Start.TimeZone);
        Assert.Equal("Asia/Tokyo", calendarEvent.End.TimeZone);
    }

    [Fact]
    public void Parse_TimedEventWithEmptyTimeZone_FallsBackToDefaultTimeZone()
    {
        var json = """
            {
              "id": "evt-1",
              "summary": "Review",
              "start": { "dateTime": "2027-01-05T14:00:00", "timeZone": "" },
              "end": { "dateTime": "2027-01-05T15:00:00", "timeZone": "" }
            }
            """;

        Assert.Equal("Europe/Stockholm", EventCreationParser.Parse(json, "Europe/Stockholm").Start.TimeZone);
    }

    [Fact]
    public void Parse_MissingStatus_MapsConfirmed()
    {
        var json = """
            {
              "id": "evt-1",
              "summary": "Unscheduled",
              "start": { "date": "2027-01-01" },
              "end": { "date": "2027-01-01" }
            }
            """;

        Assert.Equal(EventStatus.Confirmed, EventCreationParser.Parse(json, "UTC").Status);
    }

    [Theory]
    [InlineData("tentative", EventStatus.Tentative)]
    [InlineData("TENTATIVE", EventStatus.Tentative)]
    [InlineData("cancelled", EventStatus.Cancelled)]
    public void Parse_ExplicitStatus_MapsToMatchingStatusCaseInsensitively(string jsonStatus, EventStatus expected)
    {
        const string template = """
            {
              "id": "evt-1",
              "summary": "Meeting",
              "status": "STATUS_PLACEHOLDER",
              "start": { "date": "2027-01-01" },
              "end": { "date": "2027-01-01" }
            }
            """;

        var json = template.Replace("STATUS_PLACEHOLDER", jsonStatus);

        Assert.Equal(expected, EventCreationParser.Parse(json, "UTC").Status);
    }

    [Fact]
    public void Parse_UnknownStatus_Throws()
    {
        var json = """
            {
              "id": "evt-1",
              "summary": "Bogus",
              "status": "maybe",
              "start": { "date": "2027-01-01" },
              "end": { "date": "2027-01-01" }
            }
            """;

        Assert.Throws<InvalidOperationException>(() => EventCreationParser.Parse(json, "UTC"));
    }

    [Fact]
    public void Parse_MissingIdOrSummary_Throws()
    {
        const string json = """
            {
              "summary": "No id",
              "start": { "date": "2027-01-01" },
              "end": { "date": "2027-01-01" }
            }
            """;

        Assert.Throws<InvalidOperationException>(() => EventCreationParser.Parse(json, "UTC"));
    }

    [Fact]
    public void Parse_MissingStartTime_Throws()
    {
        const string json = """
            {
              "id": "evt-1",
              "summary": "No start",
              "end": { "date": "2027-01-01" }
            }
            """;

        Assert.Throws<InvalidOperationException>(() => EventCreationParser.Parse(json, "UTC"));
    }

    [Fact]
    public void Parse_UnmappableTime_Throws()
    {
        var json = """
            {
              "id": "evt-1",
              "summary": "Bad date",
              "start": { "date": "2027-02-30" },
              "end": { "date": "2027-01-01" }
            }
            """;

        Assert.Throws<InvalidOperationException>(() => EventCreationParser.Parse(json, "UTC"));
    }

    [Fact]
    public void Parse_ResponseIsAnArray_Throws()
    {
        const string json = "[ { \"id\": \"evt-1\" } ]";

        Assert.Throws<InvalidOperationException>(() => EventCreationParser.Parse(json, "UTC"));
    }

    [Fact]
    public void Parse_InvalidJson_Throws()
    {
        const string json = "not json at all";

        Assert.Throws<InvalidOperationException>(() => EventCreationParser.Parse(json, "UTC"));
    }
}
