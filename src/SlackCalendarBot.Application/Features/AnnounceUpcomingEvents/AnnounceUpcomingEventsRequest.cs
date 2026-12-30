using SlackCalendarBot.Domain.Events;

namespace SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;

public record AnnounceUpcomingEventsRequest(
    IReadOnlyList<CalendarEvent> Events,
    DateTimeOffset CurrentTime,
    IReadOnlyList<SentReminderDto> SentHistory);

public record AnnounceUpcomingEventsResponse(
    IReadOnlyList<Reminder> RemindersToSend);
