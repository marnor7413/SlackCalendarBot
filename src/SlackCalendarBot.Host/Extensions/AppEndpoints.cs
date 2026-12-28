namespace SlackCalendarBot.Host.Extensions;

/// <summary>
/// Endpoint registrations that do not belong to a single use-case slice.
/// </summary>
public static class AppEndpoints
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
