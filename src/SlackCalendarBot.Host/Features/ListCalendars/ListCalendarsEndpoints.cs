using Microsoft.AspNetCore.Mvc;

namespace SlackCalendarBot.Host.Features.ListCalendars;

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
        // The qualified name keeps the cross-project slice reference explicit: the simple name
        // "ListCalendars" resolves to this namespace's parent member before any using is consulted.
        endpoints.MapGet("/calendars", async ([FromServices] SlackCalendarBot.Application.Features.ListCalendars.ListCalendars listCalendars, CancellationToken cancellationToken) =>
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
