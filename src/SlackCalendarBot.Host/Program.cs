using SlackCalendarBot.Application.Features.CreateCalendarEvent;
using SlackCalendarBot.Application.Features.ListCalendars;
using SlackCalendarBot.Application.Features.ListUpcomingEvents;
using SlackCalendarBot.Host.Extensions;
using SlackCalendarBot.Host.Features.CreateCalendarEvent;
using SlackCalendarBot.Host.Features.ListCalendars;
using SlackCalendarBot.Host.Features.ListUpcomingEvents;
using SlackCalendarBot.Infrastructure.Calendars;
using SlackCalendarBot.Infrastructure.Extensions;
using SlackNet;
using SlackNet.AspNetCore;
using SlackNet.Events;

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

// Diagnostic Probe: Verify that Slack handlers are registered in the DI container
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var mentionHandler = services.GetService<IEventHandler<SlackNet.Events.AppMention>>();
        var messageHandler = services.GetService<IEventHandler<SlackNet.Events.MessageEvent>>();
        Console.WriteLine($"DI PROBE: AppMentionHandler found: {mentionHandler != null}");
        Console.WriteLine($"DI PROBE: MessageEventHandler found: {messageHandler != null}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"DI PROBE ERROR: {ex.Message}");
    }
}

app.MapHealthEndpoints();
app.MapListCalendarsEndpoints();
app.MapListUpcomingEventsEndpoints();
app.MapCreateCalendarEventEndpoints();

app.Run();
