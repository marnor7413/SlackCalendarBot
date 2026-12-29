using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Domain.Calendars;

namespace SlackCalendarBot.Application.Features.ListCalendars;

public sealed class ListCalendars
{
    private readonly ICalendarClient _calendarClient;

    public ListCalendars(ICalendarClient calendarClient)
    {
        _calendarClient = calendarClient;
    }

    public Task<IReadOnlyList<Calendar>> ExecuteAsync(CancellationToken cancellationToken)
    {
        return _calendarClient.ListCalendarsAsync(cancellationToken);
    }
}
