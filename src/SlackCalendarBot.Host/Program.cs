using SlackCalendarBot.Application.UseCases;
using SlackCalendarBot.Host.Extensions;
using SlackCalendarBot.Infrastructure.Calendars;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddGoogleCalendarInfrastructure(builder.Configuration);
builder.Services.AddScoped<ListCalendars>();
builder.Services.AddScoped<ListUpcomingEvents>();

var app = builder.Build();

app.MapHealthEndpoints();
app.MapListCalendarsEndpoints();
app.MapListUpcomingEventsEndpoints();

app.Run();
