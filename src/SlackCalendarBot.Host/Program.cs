using Microsoft.AspNetCore.Mvc;
using SlackCalendarBot.Application.UseCases;
using SlackCalendarBot.Host.Calendars;
using SlackCalendarBot.Infrastructure.Calendars;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGoogleCalendarInfrastructure(builder.Configuration);
builder.Services.AddScoped<ListCalendars>();

var app = builder.Build();

app.MapGet("/healthz", () => Results.Ok());

app.MapGet("/calendars", async ([FromServices] ListCalendars listCalendars, CancellationToken cancellationToken) =>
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

app.Run();
