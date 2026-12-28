using SlackCalendarBot.Application.UseCases;
using SlackCalendarBot.Host.Extensions;
using SlackCalendarBot.Infrastructure.Calendars;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGoogleCalendarInfrastructure(builder.Configuration);
builder.Services.AddScoped<ListCalendars>();

var app = builder.Build();

app.MapHealthEndpoints();
app.MapCalendarEndpoints();

app.Run();
