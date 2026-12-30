namespace SlackCalendarBot.Domain.Events;

/// <summary>
/// An event in the user's Google Calendar.
/// </summary>
public sealed record CalendarEvent
{
    /// <summary>The point in time the event was created.</summary>
    public required DateTimeOffset Created { get; init; }

    /// <summary>Unique identifier assigned by Google.</summary>
    public required string Id { get; init; }

    /// <summary>Short title of the event.</summary>
    public required string Summary { get; init; }

    /// <summary>Longer text explaining the event, or null if the event has none.</summary>
    public string? Description { get; init; }

    /// <summary>Physical or virtual location of the event, or null if it has none.</summary>
    public string? Location { get; init; }

    /// <summary>The last day for registration, or null if the event has none.</summary>
    public DateOnly? RegistrationDeadline { get; init; }

    /// <summary>The attendance status of the event.</summary>
    public required EventStatus Status { get; init; }

    /// <summary>The point in time the event starts.</summary>
    public required EventTime Start { get; init; }

    /// <summary>The point in time the event ends.</summary>
    public required EventTime End { get; init; }
}
