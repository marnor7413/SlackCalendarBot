namespace SlackCalendarBot.Domain;

/// <summary>Represents the name of a calendar event (meeting, appointment, etc.).</summary>
public sealed record EventTitle
{
    public EventTitle(string? text)
    {
        if (text is null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        string trimmed = text.Trim();

        if (trimmed.Length is 0)
        {
            throw new ArgumentException(
                "Event title must contain at least one non-whitespace character.",
                nameof(text));
        }

        Text = trimmed;
    }

    /// <summary>The cleaned-up title used to display the event.</summary>
    public string Text { get; }
}
