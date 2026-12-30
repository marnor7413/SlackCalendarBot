using Microsoft.Extensions.Options;

namespace SlackCalendarBot.Infrastructure.Configuration.Validation;

public sealed class AnnouncementsOptionsValidator : IValidateOptions<AnnouncementsOptions>
{
    public ValidateOptionsResult Validate(string? name, AnnouncementsOptions options)
    {
        if (options.PollInterval <= TimeSpan.Zero)
        {
            return ValidateOptionsResult.Fail("The configuration key 'Announcements:PollInterval' must be a positive time span.");
        }

        if (options.PreviewDays < 1)
        {
            return ValidateOptionsResult.Fail("The configuration key 'Announcements:PreviewDays' must be at least 1.");
        }

        return ValidateOptionsResult.Success;
    }
}
