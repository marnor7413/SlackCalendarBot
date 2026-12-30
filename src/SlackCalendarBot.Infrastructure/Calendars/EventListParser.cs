using System.Globalization;
using System.Text.Json;
using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Infrastructure.Calendars;

/// <summary>
/// Maps the text JSON returned by the Google Calendar MCP list_events tool to domain events.
/// </summary>
internal static class EventListParser
{
    internal static IReadOnlyList<CalendarEvent> Parse(string json, string defaultTimeZone)
    {
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(json);
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("The event list response could not be read as JSON.");
        }

        if (!root.TryGetProperty("events", out var events) ||
            events.ValueKind is not JsonValueKind.Array)
        {
            throw new InvalidOperationException("The event list response did not contain an 'events' array.");
        }

        var result = new List<CalendarEvent>(events.GetArrayLength());
        foreach (var entry in events.EnumerateArray())
        {
            var calendarEvent = MapEntry(entry, defaultTimeZone);
            if (calendarEvent is not null)
            {
                result.Add(calendarEvent);
            }
        }

        return result;
    }

    /// <summary>
    /// Returns null for an entry it cannot map, so it is skipped while the other entries are kept.
    /// </summary>
    private static CalendarEvent? MapEntry(JsonElement entry, string defaultTimeZone)
    {
        if (entry.ValueKind is not JsonValueKind.Object)
        {
            return null;
        }

        var id = GetString(entry, "id");
        var summary = GetString(entry, "summary");
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(summary))
        {
            return null;
        }

        if (!entry.TryGetProperty("start", out var start) ||
            !entry.TryGetProperty("end", out var end))
        {
            return null;
        }

        var status = MapStatus(entry);
        if (status is null)
        {
            return null;
        }

        var startTime = MapTime(start, defaultTimeZone);
        var endTime = MapTime(end, defaultTimeZone);
        if (startTime is null || endTime is null)
        {
            return null;
        }

        var createdRaw = GetString(entry, "created");
        var created = createdRaw != null && DateTimeOffset.TryParse(createdRaw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var createdMoment)
            ? createdMoment
            : DateTimeOffset.MinValue;

        return new CalendarEvent
        {
            Created = created,
            Id = id,
            Summary = summary,
            Description = GetString(entry, "description"),
            Location = GetString(entry, "location"),
            RegistrationDeadline = RegistrationDeadlineParser.Parse(GetString(entry, "description")),
            Status = status.Value,
            Start = startTime,
            End = endTime,
        };
    }

    /// <summary>
    /// A missing status means confirmed (Google's default); an unknown one makes the entry unmappable.
    /// </summary>
    private static EventStatus? MapStatus(JsonElement entry)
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
            _ => null,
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
