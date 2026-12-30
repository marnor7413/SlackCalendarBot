using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Application.Features.CreateCalendarEvent;
using SlackCalendarBot.Domain.Events;
using SlackCalendarBot.Host.Features.ListUpcomingEvents;
using SlackCalendarBot.Infrastructure.Calendars;

namespace SlackCalendarBot.Host.Features.CreateCalendarEvent;

/// <summary>
/// Endpoint registrations for the create-calendar-event use case.
/// </summary>
public static class CreateCalendarEventEndpoints
{
    /// <summary>
    /// Maps the create-event route that creates an event in Google Calendar through the Calendar MCP server.
    /// </summary>
    public static IEndpointRouteBuilder MapCreateCalendarEventEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/events", async (
            [FromBody] CreateEventRequest request,
            [FromServices] SlackCalendarBot.Application.Features.CreateCalendarEvent.CreateCalendarEvent createCalendarEvent,
            [FromServices] IOptions<CalendarOptions> calendarOptions,
            CancellationToken cancellationToken) =>
        {
            var options = calendarOptions.Value;
            try
            {
                var calendarEvent = await createCalendarEvent.ExecuteAsync(
                    request.Summary,
                    request.Description,
                    request.Location,
                    request.RegistrationDeadline,
                    request.Start.ToDomain(),
                    request.End.ToDomain(),
                    options.CalendarId,
                    options.TimeZone,
                    cancellationToken);

                return Results.Created($"/events/{calendarEvent.Id}", EventView.From(calendarEvent));
            }
            catch (NewEventRejectedException ex)
            {
                return Results.Problem(
                    title: "The event request was rejected",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status400BadRequest);
            }
            catch (EventCreationRequiresApprovalException ex)
            {
                return Results.Problem(
                    title: "Event creation requires approval",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status502BadGateway);
            }
            catch (EventCreationOutcomeUnknownException ex)
            {
                return Results.Problem(
                    title: "Event creation outcome is unknown",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status504GatewayTimeout);
            }
            catch (InvalidOperationException ex)
            {
                return Results.Problem(
                    title: "The event could not be created",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        });

        return endpoints;
    }
}
