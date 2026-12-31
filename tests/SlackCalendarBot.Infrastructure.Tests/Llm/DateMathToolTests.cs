using SlackCalendarBot.Infrastructure.Llm;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests.Llm;

public sealed class DateMathToolTests
{
    private const string InvalidDate = "Ogiltigt datum: '; Använd formatet.";
    private const string InvalidDateTime = "Ogiltig datum och tid: '; Använd formatet.";
    private const string OutOfRange = "Datumet hamnar utanför det tillåtna området (år 1–9999).";

    [Fact]
    public void DaysBetween_WhenTwoDates_ReturnsDayCount_Llm005()
    {
        var tool = Tool();

        var result = tool.DaysBetween("2026-01-01", "2026-01-08");

        Assert.Equal("7", result);
    }

    [Fact]
    public void DaysBetween_WhenFromIsAfterTo_ReturnsNegativeCount_Llm005()
    {
        var tool = Tool();

        var result = tool.DaysBetween("2026-01-08", "2026-01-01");

        Assert.Equal("-7", result);
    }

    [Fact]
    public void DaysBetween_WhenDatesMatch_ReturnsZero_Llm005()
    {
        var tool = Tool();

        var result = tool.DaysBetween("2026-01-01", "2026-01-01");

        Assert.Equal("0", result);
    }

    [Fact]
    public void DaysBetween_WhenInputIsNotADate_ReturnsSwedishErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.DaysBetween("2026-02-30", "2026-03-01");

        Assert.Equal("Ogiltigt datum: '2026-02-30'. Använd formatet yyyy-MM-dd.", result);
    }

    [Fact]
    public void DaysBetween_WhenInputIsNull_ReturnsSwedishErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.DaysBetween(null, "2026-03-01");

        Assert.Equal("Ogiltigt datum: ''. Använd formatet yyyy-MM-dd.", result);
    }

    [Fact]
    public void AddDays_WhenCountIsPositive_ReturnsLaterDate_Llm005()
    {
        var tool = Tool();

        var result = tool.AddDays("2026-01-30", 5);

        Assert.Equal("2026-02-04", result);
    }

    [Fact]
    public void AddDays_WhenCountIsNegative_ReturnsEarlierDate_Llm005()
    {
        var tool = Tool();

        var result = tool.AddDays("2026-02-01", -2);

        Assert.Equal("2026-01-30", result);
    }

    [Fact]
    public void AddDays_WhenResultCrossesYear_ReturnsDateInNextYear_Llm005()
    {
        var tool = Tool();

        var result = tool.AddDays("2026-12-29", 5);

        Assert.Equal("2027-01-03", result);
    }

    [Fact]
    public void AddDays_WhenResultExceedsYear9999_ReturnsRangeErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.AddDays("9999-12-31", 1);

        Assert.Equal(OutOfRange, result);
    }

    [Fact]
    public void AddDays_WhenResultPrecedesYearOne_ReturnsRangeErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.AddDays("0001-01-01", -1);

        Assert.Equal(OutOfRange, result);
    }

    [Fact]
    public void AddDays_WhenInputIsNull_ReturnsSwedishErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.AddDays(null, 1);

        Assert.Equal("Ogiltigt datum: ''. Använd formatet yyyy-MM-dd.", result);
    }

    [Fact]
    public void AddWeeks_WhenCountIsPositive_ReturnsLaterDate_Llm005()
    {
        var tool = Tool();

        var result = tool.AddWeeks("2026-01-01", 2);

        Assert.Equal("2026-01-15", result);
    }

    [Fact]
    public void AddWeeks_WhenCountIsNegative_ReturnsEarlierDate_Llm005()
    {
        var tool = Tool();

        var result = tool.AddWeeks("2026-01-08", -1);

        Assert.Equal("2026-01-01", result);
    }

    [Fact]
    public void AddWeeks_WhenInputIsNotADate_ReturnsSwedishErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.AddWeeks("abc", 1);

        Assert.Equal("Ogiltigt datum: 'abc'. Använd formatet yyyy-MM-dd.", result);
    }

    [Fact]
    public void AddWeeks_WhenResultPrecedesYearOne_ReturnsRangeErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.AddWeeks("0001-01-01", -1);

        Assert.Equal(OutOfRange, result);
    }

    [Fact]
    public void AddMonths_WhenCountIsPositive_ReturnsLaterDate_Llm005()
    {
        var tool = Tool();

        var result = tool.AddMonths("2026-05-15", 1);

        Assert.Equal("2026-06-15", result);
    }

    [Fact]
    public void AddMonths_WhenCountIsNegative_ReturnsEarlierDate_Llm005()
    {
        var tool = Tool();

        var result = tool.AddMonths("2026-05-15", -2);

        Assert.Equal("2026-03-15", result);
    }

    [Fact]
    public void AddMonths_WhenTargetDayDoesNotExist_ReturnsLastDayOfTargetMonth_Llm005()
    {
        var tool = Tool();

        var result = tool.AddMonths("2026-01-31", 1);

        Assert.Equal("2026-02-28", result);
    }

    [Fact]
    public void AddMonths_WhenStartIsLeapDay_ReturnsDayInFollowingMonth_Llm005()
    {
        var tool = Tool();

        var result = tool.AddMonths("2024-02-29", 1);

        Assert.Equal("2024-03-29", result);
    }

    [Fact]
    public void AddMonths_WhenResultExceedsYear9999_ReturnsRangeErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.AddMonths("9999-12-01", 1);

        Assert.Equal(OutOfRange, result);
    }

    [Fact]
    public void AddMonths_WhenResultPrecedesYearOne_ReturnsRangeErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.AddMonths("0001-01-01", -1);

        Assert.Equal(OutOfRange, result);
    }

    [Fact]
    public void Weekday_WhenDateIsThursday_ReturnsThursday_Llm005()
    {
        var tool = Tool();

        var result = tool.Weekday("2026-12-31");

        Assert.Equal("Thursday", result);
    }

    [Fact]
    public void Weekday_WhenDateIsMonday_ReturnsMonday_Llm005()
    {
        var tool = Tool();

        var result = tool.Weekday("2026-01-05");

        Assert.Equal("Monday", result);
    }

    [Fact]
    public void Weekday_WhenInputIsNotADate_ReturnsSwedishErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.Weekday("2026-02-30");

        Assert.Equal("Ogiltigt datum: '2026-02-30'. Använd formatet yyyy-MM-dd.", result);
    }

    [Fact]
    public void AddTime_WhenHoursArePositive_ReturnsLaterWallTime_Llm005()
    {
        var tool = Tool();

        var result = tool.AddTime("2026-03-29T04:00", 2, 0);

        Assert.Equal("2026-03-29T06:00", result);
    }

    [Fact]
    public void AddTime_WhenCrossingSpringTimeGap_ReturnsWallTimeForTwoRealHours_Llm005()
    {
        var tool = Tool();

        var result = tool.AddTime("2026-03-29T01:00", 2, 0);

        Assert.Equal("2026-03-29T04:00", result);
    }

    [Fact]
    public void AddTime_WhenSubtractingAcrossSpringTimeGap_ReturnsWallTimeForTwoRealHours_Llm005()
    {
        var tool = Tool();

        var result = tool.AddTime("2026-03-29T04:00", -2, 0);

        Assert.Equal("2026-03-29T01:00", result);
    }

    [Fact]
    public void AddTime_WhenCrossingMidnight_ReturnsNextDay_Llm005()
    {
        var tool = Tool();

        var result = tool.AddTime("2026-01-01T23:30", 0, 45);

        Assert.Equal("2026-01-02T00:15", result);
    }

    [Fact]
    public void AddTime_WhenMinutesGoBackwardsAcrossMidnight_ReturnsPreviousDay_Llm005()
    {
        var tool = Tool();

        var result = tool.AddTime("2026-01-02T00:15", 0, -45);

        Assert.Equal("2026-01-01T23:30", result);
    }

    [Fact]
    public void AddTime_WhenHoursCrossDayBoundary_ReturnsPreviousDay_Llm005()
    {
        var tool = Tool();

        var result = tool.AddTime("2026-01-01T10:00", -25, 0);

        Assert.Equal("2025-12-31T09:00", result);
    }

    [Fact]
    public void AddTime_WhenInputIsNotADateAndTime_ReturnsSwedishErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.AddTime("2026-02-30T10:00", 1, 0);

        Assert.Equal("Ogiltig datum och tid: '2026-02-30T10:00'. Använd formatet yyyy-MM-dd'T'HH:mm.", result);
    }

    [Fact]
    public void AddTime_WhenInputIsNull_ReturnsSwedishErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.AddTime(null, 1, 0);

        Assert.Equal("Ogiltig datum och tid: ''. Använd formatet yyyy-MM-dd'T'HH:mm.", result);
    }

    [Fact]
    public void TimeBetween_WhenThreeHoursApart_ReturnsIsoDuration_Llm005()
    {
        var tool = Tool();

        var result = tool.TimeBetween("2026-01-01T10:00", "2026-01-01T13:00");

        Assert.Equal("PT3H", result);
    }

    [Fact]
    public void TimeBetween_WhenCrossingSpringTimeGap_ReturnsTrueElapsedDuration_Llm005()
    {
        var tool = Tool();

        var result = tool.TimeBetween("2026-03-29T00:00", "2026-03-29T04:00");

        Assert.Equal("PT3H", result);
    }

    [Fact]
    public void TimeBetween_WhenCrossingFallTimeFold_ReturnsTrueElapsedDuration_Llm005()
    {
        var tool = Tool();

        var result = tool.TimeBetween("2026-10-25T01:00", "2026-10-25T04:00");

        Assert.Equal("PT4H", result);
    }

    [Fact]
    public void TimeBetween_WhenSpanningDays_ReturnsDaysHoursAndMinutes_Llm005()
    {
        var tool = Tool();

        var result = tool.TimeBetween("2026-01-01T10:00", "2026-01-03T15:30");

        Assert.Equal("P2DT5H30M", result);
    }

    [Fact]
    public void TimeBetween_WhenTimesMatch_ReturnsZeroDuration_Llm005()
    {
        var tool = Tool();

        var result = tool.TimeBetween("2026-01-01T10:00", "2026-01-01T10:00");

        Assert.Equal("PT0M", result);
    }

    [Fact]
    public void TimeBetween_WhenFromIsAfterTo_ReturnsPositiveDuration_Llm005()
    {
        var tool = Tool();

        var result = tool.TimeBetween("2026-01-02T00:15", "2026-01-01T23:30");

        Assert.Equal("PT45M", result);
    }

    [Fact]
    public void TimeBetween_WhenInputIsNotADateAndTime_ReturnsSwedishErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.TimeBetween("2026-04-31T10:00", "2026-01-01T10:00");

        Assert.Equal("Ogiltig datum och tid: '2026-04-31T10:00'. Använd formatet yyyy-MM-dd'T'HH:mm.", result);
    }

    [Fact]
    public void TimeBetween_WhenInputIsNull_ReturnsSwedishErrorMessage_Llm005()
    {
        var tool = Tool();

        var result = tool.TimeBetween(null, "2026-01-01T10:00");

        Assert.Equal("Ogiltig datum och tid: ''. Använd formatet yyyy-MM-dd'T'HH:mm.", result);
    }

    private static DateMathTool Tool() => new(TimeZoneInfo.FindSystemTimeZoneById("Europe/Stockholm"));
}
