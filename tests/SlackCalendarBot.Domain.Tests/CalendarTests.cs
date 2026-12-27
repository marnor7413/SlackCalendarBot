using SlackCalendarBot.Domain.Calendars;
using Xunit;

namespace SlackCalendarBot.Domain.Tests;

public sealed class CalendarTests
{
    [Fact]
    public void Calendar_SamePropertyValues_AreEqual()
    {
        var first = CreateCalendar();
        var second = CreateCalendar();

        Assert.Equal(first, second);
    }

    [Fact]
    public void Calendar_DifferentTimeZone_AreNotEqual()
    {
        var first = CreateCalendar();
        var second = CreateCalendar() with { TimeZone = "Asia/Tokyo" };

        Assert.NotEqual(first, second);
    }

    private static Calendar CreateCalendar() => new()
    {
        Id = "martin@example.com",
        Name = "Martin",
        Description = null,
        TimeZone = "Europe/Stockholm"
    };
}
