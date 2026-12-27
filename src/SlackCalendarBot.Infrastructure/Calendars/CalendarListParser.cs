using System.Text.Json;
using SlackCalendarBot.Domain.Calendars;

namespace SlackCalendarBot.Infrastructure.Calendars;

/// <summary>
/// Maps the text JSON returned by the Google Calendar MCP list_calendars tool to domain calendars.
/// </summary>
internal static class CalendarListParser
{
    internal static IReadOnlyList<Calendar> Parse(string json, string defaultTimeZone)
    {
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(json);
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("The calendar list response could not be read as JSON.");
        }

        if (!root.TryGetProperty("calendars", out var calendars) ||
            calendars.ValueKind is not JsonValueKind.Array)
        {
            throw new InvalidOperationException("The calendar list response did not contain a 'calendars' array.");
        }

        var result = new List<Calendar>(calendars.GetArrayLength());
        foreach (var entry in calendars.EnumerateArray())
        {
            var calendar = MapEntry(entry, defaultTimeZone);
            if (calendar is not null)
            {
                result.Add(calendar);
            }
        }

        return result;
    }

    /// <summary>
    /// Returns null for an entry it cannot map, so it is skipped while the other entries are kept.
    /// </summary>
    private static Calendar? MapEntry(JsonElement entry, string defaultTimeZone)
    {
        if (entry.ValueKind is not JsonValueKind.Object)
        {
            return null;
        }

        var id = GetString(entry, "id");
        var name = GetString(entry, "summary");
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name))
        {
            return null;
        }

        return new Calendar
        {
            Id = id,
            Name = name,
            Description = GetString(entry, "description"),
            TimeZone = GetString(entry, "timeZone") ?? defaultTimeZone,
        };
    }

    private static string? GetString(JsonElement entry, string propertyName)
    {
        return entry.TryGetProperty(propertyName, out var value) &&
            value.ValueKind is JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
