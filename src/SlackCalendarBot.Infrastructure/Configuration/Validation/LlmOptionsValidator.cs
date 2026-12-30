using Microsoft.Extensions.Options;

namespace SlackCalendarBot.Infrastructure.Configuration.Validation;

public sealed class LlmOptionsValidator : IValidateOptions<LlmOptions>
{
    public ValidateOptionsResult Validate(string? name, LlmOptions options)
    {
        if (!Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var endpoint) ||
            (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            return ValidateOptionsResult.Fail("The configuration key 'Llm:Endpoint' is missing or is not an absolute http or https URL.");
        }

        if (string.IsNullOrWhiteSpace(options.Model))
        {
            return ValidateOptionsResult.Fail("The configuration key 'Llm:Model' is missing.");
        }

        if (options.Timeout <= TimeSpan.Zero)
        {
            return ValidateOptionsResult.Fail("The configuration key 'Llm:Timeout' must be a positive time span.");
        }

        if (options.MaxCharacters < 1)
        {
            return ValidateOptionsResult.Fail("The configuration key 'Llm:MaxCharacters' must be at least 1.");
        }

        return ValidateOptionsResult.Success;
    }
}
