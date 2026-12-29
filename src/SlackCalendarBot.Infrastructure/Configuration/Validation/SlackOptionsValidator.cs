using Microsoft.Extensions.Options;

namespace SlackCalendarBot.Infrastructure.Configuration.Validation;

public sealed class SlackOptionsValidator : IValidateOptions<SlackOptions>
{
    public ValidateOptionsResult Validate(string? name, SlackOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.BotToken) || !options.BotToken.StartsWith("xoxb-"))
        {
            return ValidateOptionsResult.Fail("The configuration key 'Slack:BotToken' is missing or has an invalid prefix.");
        }

        if (string.IsNullOrWhiteSpace(options.AppToken) || !options.AppToken.StartsWith("xapp-"))
        {
            return ValidateOptionsResult.Fail("The configuration key 'Slack:AppToken' is missing or has an invalid prefix.");
        }

        if (string.IsNullOrWhiteSpace(options.ChannelId))
        {
            return ValidateOptionsResult.Fail("The configuration key 'Slack:ChannelId' is missing.");
        }

        return ValidateOptionsResult.Success;
    }
}
