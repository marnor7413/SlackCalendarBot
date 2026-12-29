using NSubstitute;
using SlackCalendarBot.Application.Features.ListCalendars;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Domain.Calendars;
using Xunit;

namespace SlackCalendarBot.Application.Tests;

public sealed class ListCalendarsTests
{
    [Fact]
    public async Task ListCalendars_ReturnsCalendarsFromClient()
    {
        var calendars = new[]
        {
            new Calendar { Id = "primary", Name = "Martin", Description = null, TimeZone = "Europe/Stockholm" }
        };
        var calendarClient = Substitute.For<ICalendarClient>();
        calendarClient.ListCalendarsAsync(Arg.Any<CancellationToken>()).Returns(calendars);
        var useCase = new ListCalendars(calendarClient);

        var result = await useCase.ExecuteAsync(CancellationToken.None);

        Assert.Equal(calendars, result);
        await calendarClient.Received(1).ListCalendarsAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListCalendars_EmptyCalendarClientResult_ReturnsEmptyList()
    {
        var calendarClient = Substitute.For<ICalendarClient>();
        calendarClient.ListCalendarsAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<Calendar>());
        var useCase = new ListCalendars(calendarClient);

        var result = await useCase.ExecuteAsync(CancellationToken.None);

        Assert.Empty(result);
    }
}
