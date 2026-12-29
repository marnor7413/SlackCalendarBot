using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Application.Features.ListUpcomingEvents;

/// <summary>
/// Lists the events of the configured calendar between now and now plus the given number of days.
/// </summary>
public sealed class ListUpcomingEvents
{
    private readonly ICalendarClient _calendarClient;
    private readonly TimeProvider _timeProvider;

    public ListUpcomingEvents(ICalendarClient calendarClient, TimeProvider timeProvider)
    {
        _calendarClient = calendarClient;
        _timeProvider = timeProvider;
    }

    public Task<IReadOnlyList<CalendarEvent>> ExecuteAsync(
        string calendarId,
        int daysAhead,
        string timeZone,
        CancellationToken cancellationToken)
    {
        var start = _timeProvider.GetUtcNow();
        var end = start.AddDays(daysAhead);
        return _calendarClient.ListUpcomingEventsAsync(calendarId, start, end, timeZone, cancellationToken);
    }
}
