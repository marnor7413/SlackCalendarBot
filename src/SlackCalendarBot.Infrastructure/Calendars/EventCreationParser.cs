using System.Globalization;
using System.Text.Json;
using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Infrastructure.Calendars;

/// <summary>
/// Maps the text JSON returned by the Google Calendar MCP create_event tool to the created domain event.
/// Unlike list_events the response is a single Event object, and anything that cannot be read is
/// an error, because the client must return the created event.
/// </summary>
internal static class EventCreationParser
{
    internal static CalendarEvent Parse(string json, string defaultTimeZone)
    {
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(json);
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("The create_event response could not be read as JSON.");
        }

        if (root.ValueKind is not JsonValueKind.Object)
        {
            throw new InvalidOperationException("The create_event response did not contain an event object.");
        }

        var id = GetString(root, "id");
        var summary = GetString(root, "summary");
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(summary))
        {
            throw new InvalidOperationException("The create_event response did not describe the created event.");
        }

        if (!root.TryGetProperty("start", out var start) ||
            !root.TryGetProperty("end", out var end))
        {
            throw new InvalidOperationException("The create_event response did not contain the event's start and end times.");
        }

        var status = MapStatus(root);
        var startTime = MapTime(start, defaultTimeZone);
        var endTime = MapTime(end, defaultTimeZone);
        if (startTime is null || endTime is null)
        {
            throw new InvalidOperationException("The create_event response did not contain readable event times.");
        }

        var createdRaw = GetString(root, "created");
        var created = createdRaw != null && DateTimeOffset.TryParse(createdRaw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var createdMoment)
            ? createdMoment
            : DateTimeOffset.MinValue;

        return new CalendarEvent
        {
            Created = created,
            Id = id,
            Summary = summary,
            Description = GetString(root, "description"),
            Location = GetString(root, "location"),
            RegistrationDeadline = RegistrationDeadlineParser.Parse(GetString(root, "description")),
            Status = status,
            Start = startTime,
            End = endTime,
        };
    }

    /// <summary>
    /// A missing status means confirmed (Google's default); an unknown one makes the response unusable.
    /// </summary>
    private static EventStatus MapStatus(JsonElement entry)
    {
        var raw = GetString(entry, "status");
        if (raw is null)
        {
            return EventStatus.Confirmed;
        }

        return raw.ToLowerInvariant() switch
        {
            "confirmed" => EventStatus.Confirmed,
            "tentative" => EventStatus.Tentative,
            "cancelled" => EventStatus.Cancelled,
            _ => throw new InvalidOperationException($"The create_event response stated an unknown event status: '{raw}'."),
        };
    }

    private static EventTime? MapTime(JsonElement element, string defaultTimeZone)
    {
        if (element.ValueKind is not JsonValueKind.Object)
        {
            return null;
        }

        // All-day event: { "date": "2027-01-01" } — a whole day, no time and no time zone.
        if (element.TryGetProperty("date", out var date) &&
            date.ValueKind is JsonValueKind.String &&
            DateOnly.TryParse(date.GetString(), CultureInfo.InvariantCulture, out var day))
        {
            return new EventTime
            {
                Date = day,
                Time = null,
                TimeZone = null,
            };
        }

        // Timed event: { "dateTime": "2027-01-01T10:00:00+01:00" }, optionally with a "timeZone".
        if (element.TryGetProperty("dateTime", out var dateTime) &&
            dateTime.ValueKind is JsonValueKind.String &&
            DateTimeOffset.TryParse(dateTime.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var moment))
        {
            var timeZone = GetString(element, "timeZone");

            return new EventTime
            {
                Date = new DateOnly(moment.Year, moment.Month, moment.Day),
                Time = new TimeOnly(moment.Hour, moment.Minute, moment.Second),
                TimeZone = string.IsNullOrWhiteSpace(timeZone) ? defaultTimeZone : timeZone,
            };
        }

        return null;
    }

    private static string? GetString(JsonElement entry, string propertyName)
    {
        return entry.TryGetProperty(propertyName, out var value) &&
            value.ValueKind is JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
