using Microsoft.AspNetCore.Mvc;
using SlackCalendarBot.Application.UseCases;
using SlackCalendarBot.Host.Calendars;

namespace SlackCalendarBot.Host.Extensions;

/// <summary>
/// Endpoint registrations for the list-calendars use case.
/// </summary>
public static class ListCalendarsEndpoints
{
    /// <summary>
    /// Maps the calendar-list route that reads from Google Calendar.
    /// </summary>
    public static IEndpointRouteBuilder MapListCalendarsEndpoints(this IEndpointRouteBuilder endpoints)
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
