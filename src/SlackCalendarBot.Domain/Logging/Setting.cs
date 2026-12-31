namespace SlackCalendarBot.Domain.Logging;

/// <summary>
/// A small settings row the owner can change while the bot is running (LOG-002).
/// </summary>
public class Setting
{
    public string Key { get; set; } = null!;

    public string Value { get; set; } = null!;
}
