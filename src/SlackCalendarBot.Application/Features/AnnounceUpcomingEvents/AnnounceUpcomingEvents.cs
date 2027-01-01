using System.Globalization;
using SlackCalendarBot.Domain.Events;
using SlackCalendarBot.Domain.Announcements;

namespace SlackCalendarBot.Application.Features.AnnounceUpcomingEvents;

public sealed class AnnounceUpcomingEventsService
{
    public AnnounceUpcomingEventsResponse Execute(AnnounceUpcomingEventsRequest request)
    {
        var remindersToSend = new List<Reminder>();
        var processedEventIds = new HashSet<string>();

        // Priority 1: OneHour reminders
        foreach (var @event in request.Events)
        {
            if (@event.Status == EventStatus.Cancelled) continue;
            if (processedEventIds.Contains(@event.Id)) continue;

            if (TryGetOneHourReminder(@event, request.CurrentTime, request.SentHistory, out var reminder) && reminder != null)
            {
                remindersToSend.Add(reminder);
                processedEventIds.Add(@event.Id);
            }
        }


        // Priority 2: Others (SevenDays, DayBefore, Late)
        foreach (var @event in request.Events)
        {
            if (@event.Status == EventStatus.Cancelled) continue;
            if (processedEventIds.Contains(@event.Id)) continue;

            if (TryGetOtherReminder(@event, request.CurrentTime, request.SentHistory, out var reminder) && reminder != null)
            {
                remindersToSend.Add(reminder);
                processedEventIds.Add(@event.Id);
            }
        }

        // Registration reminders are their own messages (ANN-007): unlike the two passes above,
        // one may be due on the same day as an event reminder, so it is not gated by processedEventIds.
        foreach (var @event in request.Events)
        {
            if (@event.Status == EventStatus.Cancelled) continue;

            if (TryGetRegistrationReminder(@event, request.CurrentTime, request.SentHistory, out var reminder) && reminder != null)
            {
                remindersToSend.Add(reminder);
            }
        }

        return new AnnounceUpcomingEventsResponse(remindersToSend);
    }

    private bool TryGetOneHourReminder(CalendarEvent @event, DateTimeOffset now, IReadOnlyList<SentReminderDto> history, out Reminder? reminder)
    {
        reminder = null;
        if (@event.Start.Time == null) return false;

        var tz = @event.Start.TimeZone ?? "UTC";
        var localNow = ConvertToLocal(tz, now);
        var startLocal = ConvertToLocal(tz, @event.Start);

        if (localNow >= startLocal) return false;

        var diff = startLocal - localNow;
        if (diff.TotalMinutes > 60) return false;

        var startText = GetStartAsText(@event.Start);
        if (IsAlreadySent(@event.Id, startText, ReminderType.OneHour, history)) return false;

        // ANN-009: skipped if already announced less than two hours earlier
        if (HasBeenAnnouncedRecently(@event.Id, startText, localNow, history)) return false;

        reminder = new Reminder(@event.Id, @event.Summary, startText, ReminderType.OneHour, "Om en stund");
        return true;
    }

    private bool TryGetOtherReminder(CalendarEvent @event, DateTimeOffset now, IReadOnlyList<SentReminderDto> history, out Reminder? reminder)
    {
        reminder = null;
        var tz = @event.Start.TimeZone ?? "UTC";
        var localNow = ConvertToLocal(tz, now);
        var startLocal = ConvertToLocal(tz, @event.Start);
        var startText = GetStartAsText(@event.Start);

        if (localNow >= startLocal && @event.Start.Time != null) return false;

        // 1. SevenDays
        if (IsDue(localNow, startLocal, -7, out var msg7))
        {
            if (!IsAlreadySent(@event.Id, startText, ReminderType.SevenDays, history))
            {
                reminder = new Reminder(@event.Id, @event.Summary, startText, ReminderType.SevenDays, msg7);
                return true;
            }
        }

        // 2. DayBefore
        if (IsDue(localNow, startLocal, -1, out var msg1))
        {
            if (!IsAlreadySent(@event.Id, startText, ReminderType.DayBefore, history))
            {
                reminder = new Reminder(@event.Id, @event.Summary, startText, ReminderType.DayBefore, msg1);
                return true;
            }
        }

        // 3. Late
        if (TryGetLateReminder(@event, localNow, startLocal, startText, history, out var lateReminder))
        {
            reminder = lateReminder;
            return true;
        }

        return false;
    }

    private bool TryGetLateReminder(CalendarEvent @event, DateTimeOffset localNow, DateTimeOffset startLocal, string startText, IReadOnlyList<SentReminderDto> history, out Reminder? reminder)
    {
        reminder = null;
        if (IsAlreadyAnnounced(@event.Id, startText, history)) return false;

        var daysUntil = (startLocal.Date - localNow.Date).Days;

        // Late: Day D-6 to D-2
        if (daysUntil >= 2 && daysUntil <= 6)
        {
            if (localNow.Hour >= 9)
            {
                // created before 09:00 today
                var createdLocal = ConvertToLocal(@event.Start.TimeZone ?? "UTC", @event.Created);
                var today9am = new DateTimeOffset(localNow.Year, localNow.Month, localNow.Day, 9, 0, 0, localNow.Offset);

                if (createdLocal < today9am)
                {
                    reminder = new Reminder(@event.Id, @event.Summary, startText, ReminderType.Late, $"Om {daysUntil} dagar");
                    return true;
                }
            }
        }
        // Late: Day D
        else if (daysUntil == 0)
        {
            if (localNow.Hour >= 9 || (@event.Start.Time != null && startLocal <= new DateTimeOffset(localNow.Year, localNow.Month, localNow.Day, 9, 0, 0, localNow.Offset)))
            {
                reminder = new Reminder(@event.Id, @event.Summary, startText, ReminderType.Late, "I dag");
                return true;
            }
        }

        return false;
    }

    // ANN-008: due at 09:00 on the day seven days before the deadline, and again on the deadline day.
    // Keyed on the deadline date, so a moved deadline (ANN-005) gets new reminders and each due day
    // stays its own row in the sent-reminder history (ANN-004). Staying due until end of day makes a
    // failed send retryable later the same day (ANN-010), and skipped once the due day has passed.
    private bool TryGetRegistrationReminder(CalendarEvent @event, DateTimeOffset now, IReadOnlyList<SentReminderDto> history, out Reminder? reminder)
    {
        reminder = null;
        if (@event.RegistrationDeadline == null) return false;

        var deadline = @event.RegistrationDeadline.Value;
        var deadlineText = GetDeadlineAsText(deadline);
        var localNow = ConvertToLocal(@event.Start.TimeZone ?? "UTC", now);

        if (IsRegistrationDue(localNow, deadline.AddDays(-7)) && !IsAlreadySent(@event.Id, deadlineText, ReminderType.RegistrationSevenDays, history))
        {
            reminder = new Reminder(@event.Id, @event.Summary, deadlineText, ReminderType.RegistrationSevenDays, "Anmälan senast om sju dagar");
            return true;
        }

        if (IsRegistrationDue(localNow, deadline) && !IsAlreadySent(@event.Id, deadlineText, ReminderType.RegistrationDeadline, history))
        {
            reminder = new Reminder(@event.Id, @event.Summary, deadlineText, ReminderType.RegistrationDeadline, "Anmälan senast i dag");
            return true;
        }

        return false;
    }

    private static bool IsRegistrationDue(DateTimeOffset localNow, DateOnly dueDate)
    {
        return DateOnly.FromDateTime(localNow.Date) == dueDate && localNow.Hour >= 9;
    }

    private static string GetDeadlineAsText(DateOnly deadline)
    {
        return deadline.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private bool IsDue(DateTimeOffset localNow, DateTimeOffset startLocal, int daysOffset, out string message)
    {
        message = string.Empty;
        var targetDate = startLocal.Date.AddDays(daysOffset);
        if (localNow.Date == targetDate && localNow.Hour >= 9)
        {
            message = daysOffset == -7 ? "Om en vecka" : "I morgon";
            return true;
        }
        return false;
    }

    private bool IsAlreadySent(string eventId, string startText, ReminderType type, IReadOnlyList<SentReminderDto> history)
    {
        return history.Any(h => h.EventId == eventId && h.StartAsText == startText && h.Type == type);
    }

    private bool IsAlreadyAnnounced(string eventId, string startText, IReadOnlyList<SentReminderDto> history)
    {
        return history.Any(h => h.EventId == eventId && h.StartAsText == startText);
    }

    private bool HasBeenAnnouncedRecently(string eventId, string startText, DateTimeOffset localNow, IReadOnlyList<SentReminderDto> history)
    {
        return history.Any(h => h.EventId == eventId && h.StartAsText == startText && (localNow - h.SentAt).TotalHours < 2);
    }

    private string GetStartAsText(EventTime eventTime)
    {
        if (eventTime.Time == null) return eventTime.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return $"{eventTime.Date:yyyy-MM-dd} {eventTime.Time:HH:mm}";
    }

    private DateTimeOffset ConvertToLocal(string timeZoneId, DateTimeOffset utc)
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeFromUtc(utc.UtcDateTime, tz), tz.GetUtcOffset(utc));
    }

    private DateTimeOffset ConvertToLocal(string timeZoneId, EventTime eventTime)
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        var localDate = eventTime.Date;

        DateTime localDateTime;
        if (eventTime.Time == null)
        {
            localDateTime = new DateTime(localDate.Year, localDate.Month, localDate.Day);
        }
        else
        {
            localDateTime = new DateTime(localDate.Year, localDate.Month, localDate.Day, eventTime.Time.Value.Hour, eventTime.Time.Value.Minute, eventTime.Time.Value.Second);
        }

        var offset = tz.GetUtcOffset(localDateTime);
        return new DateTimeOffset(localDateTime, offset);
    }
}
