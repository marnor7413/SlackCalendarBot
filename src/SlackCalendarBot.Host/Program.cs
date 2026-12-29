using SlackCalendarBot.Application.Features.CreateCalendarEvent;
using SlackCalendarBot.Application.Features.ListCalendars;
using SlackCalendarBot.Application.Features.ListUpcomingEvents;
using SlackCalendarBot.Host.Extensions;
using SlackCalendarBot.Host.Features.CreateCalendarEvent;
using SlackCalendarBot.Host.Features.ListCalendars;
using SlackCalendarBot.Host.Features.ListUpcomingEvents;
using SlackCalendarBot.Infrastructure.Calendars;
using SlackCalendarBot.Infrastructure.Extensions;
using SlackNet.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddGoogleCalendarInfrastructure(builder.Configuration);
builder.Services.AddSlackInfrastructure(builder.Configuration);

builder.Services.AddSlackNet(c =>
{
    c.UseApiToken(builder.Configuration["Slack:BotToken"]);
    c.UseAppLevelToken(builder.Configuration["Slack:AppToken"]);
    c.UseSocketMode(true);
});

builder.Services.AddScoped<ListCalendars>();
builder.Services.AddScoped<ListUpcomingEvents>();
builder.Services.AddScoped<CreateCalendarEvent>();

var app = builder.Build();

app.MapHealthEndpoints();
app.MapListCalendarsEndpoints();
app.MapListUpcomingEventsEndpoints();
app.MapCreateCalendarEventEndpoints();

app.Run();
