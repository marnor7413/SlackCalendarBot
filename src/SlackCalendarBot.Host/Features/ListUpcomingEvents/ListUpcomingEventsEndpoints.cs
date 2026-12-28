using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Infrastructure.Calendars;

namespace SlackCalendarBot.Host.Features.ListUpcomingEvents;

/// <summary>
/// Endpoint registrations for the list-upcoming-events use case.
/// </summary>
public static class ListUpcomingEventsEndpoints
{
    /// <summary>
    /// Maps the upcoming-events route that reads from Google Calendar through the Calendar MCP server.
    /// </summary>
    public static IEndpointRouteBuilder MapListUpcomingEventsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // The qualified name keeps the cross-project slice reference explicit: the simple name
        // "ListUpcomingEvents" resolves to this namespace's parent member before any using is consulted.
        endpoints.MapGet("/events", async ([FromServices] SlackCalendarBot.Application.Features.ListUpcomingEvents.ListUpcomingEvents listUpcomingEvents, [FromServices] IOptions<CalendarOptions> calendarOptions, CancellationToken cancellationToken) =>
        {
            var options = calendarOptions.Value;
            try
            {
                var events = await listUpcomingEvents.ExecuteAsync(options.CalendarId, options.DaysAhead, options.TimeZone, cancellationToken);
                return Results.Json(events.Select(calendarEvent => EventView.From(calendarEvent)));
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "The events could not be listed",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        });
        return endpoints;
    }
}
