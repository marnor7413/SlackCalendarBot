using System.Globalization;

namespace SlackCalendarBot.Infrastructure.Llm;

/// <summary>
/// Date and time calculations for the LLM (LLM-005). Wall times are interpreted in the supplied time
/// zone, which must be the configured <c>Calendar:TimeZone</c>, so the change between summer and winter
/// time never shifts a result. Expected failures — unparseable input, impossible dates — return a clear
/// Swedish error string as the tool result and never throw.
/// </summary>
public sealed class DateMathTool
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string DateTimeFormat = "yyyy-MM-dd'T'HH:mm";
    private const string OutOfRangeResult = "Datumet hamnar utanför det tillåtna området (år 1–9999).";

    private readonly TimeZoneInfo _timeZone;

    public DateMathTool(TimeZoneInfo timeZone)
    {
        _timeZone = timeZone;
    }

    /// <summary>The signed number of days between two dates; negative when fromDate is after toDate.</summary>
    public string DaysBetween(string? fromDate, string? toDate)
    {
        if (!TryParseDate(fromDate, out var from)) return InvalidDate(fromDate);
        if (!TryParseDate(toDate, out var to)) return InvalidDate(toDate);

        return (to.DayNumber - from.DayNumber).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>LLM-005: adds days to a date; a negative count subtracts days.</summary>
    public string AddDays(string? date, int days)
        => ShiftDate(date, d => d.AddDays(days));

    /// <summary>LLM-005: adds whole weeks to a date; a negative count subtracts weeks.</summary>
    public string AddWeeks(string? date, int weeks)
        => ShiftDate(date, d => d.AddDays(7 * weeks));

    /// <summary>LLM-005: adds months to a date; a negative count subtracts months. A target date that does not exist, such as Jan 31 plus one month, becomes the last day of the target month.</summary>
    public string AddMonths(string? date, int months)
        => ShiftDate(date, d => d.AddMonths(months));

    /// <summary>LLM-005: the weekday of a date.</summary>
    public string Weekday(string? date)
    {
        if (!TryParseDate(date, out var parsed)) return InvalidDate(date);

        // Enum.ToString(IFormatProvider) is obsolete; Enum names are language-neutral.
        return parsed.DayOfWeek.ToString();
    }

    /// <summary>LLM-005: adds hours and minutes to a wall date and time; negative values subtract. The result is the wall time in the configured time zone.</summary>
    public string AddTime(string? dateTime, int hours, int minutes)
    {
        if (!TryParseDateTime(dateTime, out var local)) return InvalidDateTime(dateTime);

        var duration = TimeSpan.FromHours(hours).Add(TimeSpan.FromMinutes(minutes));
        var result = ToLocal(ToUtc(local).Add(duration));

        return result.ToString(DateTimeFormat, CultureInfo.InvariantCulture);
    }

    /// <summary>LLM-005: the true elapsed time between two wall date and times in the configured time zone, as an ISO 8601 duration.</summary>
    public string TimeBetween(string? fromDateTime, string? toDateTime)
    {
        if (!TryParseDateTime(fromDateTime, out var from)) return InvalidDateTime(fromDateTime);
        if (!TryParseDateTime(toDateTime, out var to)) return InvalidDateTime(toDateTime);

        var duration = ToUtc(to) - ToUtc(from);

        return FormatDuration(duration);
    }

    private DateTime ToUtc(DateTime local) => new DateTimeOffset(local, _timeZone.GetUtcOffset(local)).UtcDateTime;

    private DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, _timeZone);

    private string ShiftDate(string? date, Func<DateOnly, DateOnly> shift)
    {
        if (!TryParseDate(date, out var parsed)) return InvalidDate(date);
        try
        {
            return shift(parsed).ToString(DateFormat, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or OverflowException)
        {
            return OutOfRangeResult;
        }
    }

    private bool TryParseDate(string? value, out DateOnly date)
        => DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private bool TryParseDateTime(string? value, out DateTime dateTime)
        => DateTime.TryParseExact(value, DateTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out dateTime);

    private static string FormatDuration(TimeSpan duration)
    {
        var span = duration.Duration();
        if (span == TimeSpan.Zero)
        {
            return "PT0M";
        }

        var result = "P";
        if (span.Days > 0)
        {
            result += $"{span.Days}D";
        }

        // ISO 8601 requires the time designator "T" whenever time components are not preceded by a day component.
        var time = string.Concat(
            span.Hours > 0 ? $"{span.Hours}H" : null,
            span.Minutes > 0 ? $"{span.Minutes}M" : null);

        return time.Length > 0 ? result + "T" + time : result;
    }

    private static string InvalidDate(string? input) => $"Ogiltigt datum: '{input}'. Använd formatet {DateFormat}.";

    private static string InvalidDateTime(string? input) => $"Ogiltig datum och tid: '{input}'. Använd formatet {DateTimeFormat}.";
}
