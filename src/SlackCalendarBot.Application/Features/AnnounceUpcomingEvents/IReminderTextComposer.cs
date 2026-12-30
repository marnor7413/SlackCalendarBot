namespace SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;

/// <summary>
/// Composes the Swedish text of a due reminder (ANN-013): LLM worded text built only on the
/// stored facts (ANN-006) where possible, otherwise the standard template. A failed
/// composition never throws, because the reminder is always sent.
/// </summary>
public interface IReminderTextComposer
{
    Task<string> ComposeAsync(ReminderFacts facts, CancellationToken cancellationToken);
}
