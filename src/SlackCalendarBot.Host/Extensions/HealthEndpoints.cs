namespace SlackCalendarBot.Host.Extensions;

/// <summary>
/// Endpoint registrations that are not part of a use-case slice.
/// </summary>
public static class HealthEndpoints
{
    /// <summary>
    /// Maps the health-check route used to probe that the bot is alive.
    /// </summary>
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/healthz", () => Results.Ok());
        return endpoints;
    }
}
