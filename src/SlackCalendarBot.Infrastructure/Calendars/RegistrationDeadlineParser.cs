using System.Globalization;

namespace SlackCalendarBot.Infrastructure.Calendars;

/// <summary>
/// Reads the registration deadline back out of a calendar description (CAL-011): the deadline is
/// stored as the line "Anmälan senast &lt;date&gt;", so any description without a valid line simply has no deadline.
/// </summary>
internal static class RegistrationDeadlineParser
{
    private const string DeadlinePrefix = "Anmälan senast ";

    internal static DateOnly? Parse(string? description)
    {
        if (description is null)
        {
            return null;
        }

        foreach (var line in description.Split('\n'))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith(DeadlinePrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var datePart = trimmed[DeadlinePrefix.Length..].Trim();
            return DateOnly.TryParse(datePart, CultureInfo.InvariantCulture, out var deadline)
                ? deadline
                : null;
        }

        return null;
    }
}
