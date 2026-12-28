using Microsoft.AspNetCore.Mvc;
using SlackCalendarBot.Application.UseCases;
using SlackCalendarBot.Host.Calendars;

namespace SlackCalendarBot.Host.Extensions;

/// <summary>
/// Routes that expose the connected Google Calendar.
/// </summary>
public static class CalendarEndpoints
{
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

        return endpoints;
    }
}
