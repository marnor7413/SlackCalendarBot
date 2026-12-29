using Microsoft.Extensions.Options;
using SlackCalendarBot.Application.Abstractions;
using SlackCalendarBot.Infrastructure.Configuration;

namespace SlackCalendarBot.Infrastructure.Slack;

public sealed class SlackConfiguration : ISlackConfiguration
{
    private readonly SlackOptions _options;

    public SlackConfiguration(IOptions<SlackOptions> options)
    {
        _options = options.Value;
    }

    public string AppointedChannelId => _options.ChannelId;
}
