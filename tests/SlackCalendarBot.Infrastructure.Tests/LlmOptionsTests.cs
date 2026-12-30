using Microsoft.Extensions.Options;
using SlackCalendarBot.Infrastructure.Configuration;
using SlackCalendarBot.Infrastructure.Configuration.Validation;
using Xunit;

namespace SlackCalendarBot.Infrastructure.Tests;

public sealed class LlmOptionsTests
{
    private readonly LlmOptionsValidator _validator = new();

    private static LlmOptions Defaults() =>
        new() { Endpoint = "http://localhost:11434", Model = "qwen3.8:27b" };

    [Fact]
    public void Validate_WhenOptionsAreValid_ReturnsSuccess_Ann013()
    {
        var result = _validator.Validate(null, Defaults());

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v1")]
    [InlineData("ftp://example.com/")]
    public void Validate_WhenEndpointIsInvalid_ReturnsFailureWithKeyName_Ann013(string? endpoint)
    {
        var options = Defaults() with { Endpoint = endpoint! };

        var result = _validator.Validate(null, options);

        Assert.False(result.Succeeded);
        Assert.Contains("Llm:Endpoint", result.FailureMessage!);
        if (endpoint is not null and not "") Assert.DoesNotContain(endpoint, result.FailureMessage!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_WhenModelIsMissing_ReturnsFailureWithKeyName_Ann013(string? model)
    {
        var options = Defaults() with { Model = model! };

        var result = _validator.Validate(null, options);

        Assert.False(result.Succeeded);
        Assert.Contains("Llm:Model", result.FailureMessage!);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1000)]
    public void Validate_WhenTimeoutIsNotPositive_ReturnsFailureWithKeyName_Ann013(int milliseconds)
    {
        var options = Defaults() with { Timeout = TimeSpan.FromMilliseconds(milliseconds) };

        var result = _validator.Validate(null, options);

        Assert.False(result.Succeeded);
        Assert.Contains("Llm:Timeout", result.FailureMessage!);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_WhenMaxCharactersIsLessThanOne_ReturnsFailureWithKeyName_Ann013(int maxCharacters)
    {
        var options = Defaults() with { MaxCharacters = maxCharacters };

        var result = _validator.Validate(null, options);

        Assert.False(result.Succeeded);
        Assert.Contains("Llm:MaxCharacters", result.FailureMessage!);
    }
}
