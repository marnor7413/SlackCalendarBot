using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Abstractions;

namespace SlackCalendarBot.Infrastructure.Calendars;

public sealed class CalendarConfiguration : ICalendarConfiguration
{
    private readonly CalendarOptions _options;

    public CalendarConfiguration(IOptions<CalendarOptions> options)
    {
        _options = options.Value;
    }

    public string CalendarId => _options.CalendarId;

    public int DaysAhead => _options.DaysAhead;

    public string TimeZone => _options.TimeZone;
}
