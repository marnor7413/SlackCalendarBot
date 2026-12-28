using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.UseCases;
using SlackCalendarBot.Host.Calendars;
using SlackCalendarBot.Infrastructure.Calendars;

namespace SlackCalendarBot.Host.Extensions;

/// <summary>
/// Endpoint registrations for the bot's HTTP API.
/// </summary>
public static class AppEndpoints
{
    /// <summary>
    /// Maps the health-check route used to probe that the bot is alive.
    /// </summary>
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/healthz", () => Results.Ok());
        return endpoints;
    }

    /// <summary>
    /// Maps the calendar routes that read from Google Calendar through the Calendar MCP server.
    /// </summary>
    public static IEndpointRouteBuilder MapCalendarEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/calendars", async ([FromServices] ListCalendars listCalendars, CancellationToken cancellationToken) =>
        {
            try
            {
                var calendars = await listCalendars.ExecuteAsync(cancellationToken);
                return Results.Json(calendars.Select(calendar => CalendarView.From(calendar)));
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "The calendars could not be listed",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        });

        endpoints.MapGet("/events", async ([FromServices] ListUpcomingEvents listUpcomingEvents, [FromServices] IOptions<CalendarOptions> calendarOptions, CancellationToken cancellationToken) =>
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
