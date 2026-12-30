using SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;
using SlackCalendarBot.Application.Features.CreateCalendarEvent;
using SlackCalendarBot.Application.Features.ListCalendars;
using SlackCalendarBot.Application.Features.ListUpcomingEvents;
using SlackCalendarBot.Host.Extensions;
using SlackCalendarBot.Host.Features.Announcements;
using SlackCalendarBot.Host.Features.CreateCalendarEvent;
using SlackCalendarBot.Host.Features.ListCalendars;
using SlackCalendarBot.Host.Features.ListUpcomingEvents;
using SlackCalendarBot.Infrastructure.Calendars;
using SlackCalendarBot.Infrastructure.Extensions;
using SlackCalendarBot.Infrastructure.Slack;
using SlackNet;
using SlackNet.AspNetCore;
using SlackNet.Events;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration
    .AddJsonFile(
        $"appsettings.{builder.Environment.EnvironmentName}.user.json",
        optional: true,
        reloadOnChange: true)
    .AddEnvironmentVariables()
    .AddCommandLine(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddGoogleCalendarInfrastructure(builder.Configuration);
builder.Services.AddSlackInfrastructure(builder.Configuration);
builder.Services.AddAnnouncementInfrastructure(builder.Configuration);
builder.Services.AddLlmInfrastructure(builder.Configuration);

builder.Services.AddSlackNet(c => c
    .UseApiToken(builder.Configuration["Slack:BotToken"])
    .UseAppLevelToken(builder.Configuration["Slack:AppToken"])
    .RegisterEventHandler<AppMention, SlackMentionHandler>()
    .RegisterEventHandler<MessageEvent, SlackMessageHandler>()
    .UseSocketMode(true));

builder.Services.AddScoped<ListCalendars>();
builder.Services.AddScoped<ListUpcomingEvents>();
builder.Services.AddScoped<CreateCalendarEvent>();
builder.Services.AddScoped<SendAnnouncements>();
builder.Services.AddHostedService<AnnouncementsWorker>();

var app = builder.Build();

app.MapHealthEndpoints();
app.MapListCalendarsEndpoints();
app.MapListUpcomingEventsEndpoints();
app.MapCreateCalendarEventEndpoints();

app.Run();