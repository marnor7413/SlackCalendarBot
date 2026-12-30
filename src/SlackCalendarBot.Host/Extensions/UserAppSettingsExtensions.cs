namespace SlackCalendarBot.Host.Extensions;

/// <summary>
/// Loads the never-committed <c>appsettings.{environment}.user.json</c> beside the Host's
/// <c>appsettings.json</c>, so a machine can override committed settings without committing
/// them. It overrides <c>appsettings.json</c> and <c>appsettings.{environment}.json</c>, but
/// environment variables and command line arguments still win — both are re-added
/// afterwards to restore their precedence.
/// </summary>
public static class UserAppSettingsExtensions
{
    /// <summary>
    /// Adds the local user settings file as an optional, reload-on-change configuration
    /// source, then re-adds environment variables and command line arguments. A corrupt
    /// file fails startup, and the error names the file.
    /// </summary>
    public static WebApplicationBuilder AddLocalUserAppSettings(this WebApplicationBuilder builder, string[] args)
    {
        if (builder.Environment.IsDevelopment())
        {
            builder.Configuration
                .AddJsonFile(
                    $"appsettings.{builder.Environment.EnvironmentName}.user.json",
                    optional: true,
                    reloadOnChange: true)
                .AddUserSecrets<Program>(optional: true);
        }
        
        builder.Configuration
            .AddEnvironmentVariables()
            .AddCommandLine(args);

        return builder;
    }
}
