# Business rules: Announcements

Announcing upcoming calendar events in Slack.

## Current rules

### ANN-001: The bot announces upcoming events in Slack
- Status: Active
- Added: 2026-12-28
- Rule: The bot announces upcoming calendar events in Slack.
- Why: Today the chairperson or a board member has to remember to post reminders in the Slack channel by hand, for example "REMINDER: cleaning day on Saturday" or "Don't forget to sign up for the annual general meeting". The bot takes over that work, so reminders do not depend on someone remembering them.

### ANN-002: When reminders are sent
- Status: Active
- Added: 2026-12-28
- Rule: The bot reminds 7 days before and the day before, at 09:00 Swedish time.
- Why: Members need time to plan, and a reminder close to the event.

### ANN-003: Events added late
- Status: Active
- Added: 2026-12-28
- Rule: If the 7-day reminder has already passed, the bot announces the event at the next 09:00 and then reminds the day before as usual, but never twice on the same day. If the event starts before the next 09:00, it is announced immediately.
- Why: Late events must not go unnoticed.

### ANN-004: No repeated reminders
- Status: Active
- Added: 2026-12-28
- Rule: The same reminder is never sent twice, even after a restart.
- Why: Repeated messages make members ignore the bot.

### ANN-005: Changed events
- Status: Active
- Added: 2026-12-28
- Rule: A moved event gets new reminders for the new date. A deleted or cancelled event is not announced.
- Why: Reminders must match the calendar.

### ANN-006: The facts come from stored data
- Status: Active
- Added: 2026-12-28
- Rule: The LLM may word the reminder, but title, date, time, place and registration deadline must match the stored data exactly.
- Why: The LLM can otherwise change or invent details.

### ANN-007: Registration reminders
- Status: Active
- Added: 2026-12-28
- Rule: If an event has a registration deadline, the bot also reminds members to register before it passes.
- Why: The board posts these reminders by hand today.

### ANN-008: When registration reminders are sent
- Status: Active
- Added: 2026-12-28
- Rule: 7 days before the deadline and on the deadline day, at 09:00 Swedish time.
- Why: Members need time to decide, and a last chance to register.


### ANN-009: Reminder one hour before
- Status: Active
- Added: 2026-12-29
- Rule: For events with a start time, the bot also reminds about one hour before the start. All-day events get no such reminder. It is skipped if the event was already announced less than two hours earlier.
- Why: Members should not miss an event on the day, but not get two messages close together.

### ANN-010: Missed reminders
- Status: Active
- Added: 2026-12-30
- Rule: If a reminder could not be sent when it was due, because the bot was not running or Slack answered with an error, the bot tries again, but only on the same day and before the event starts. Otherwise it is skipped. If it is unclear whether Slack received the reminder, it is not sent again. An event that has never been announced is then handled by ANN-003.
- Why: A late reminder is better than none, but an outdated one is confusing and a repeated one is annoying.

### ANN-011: Events over several days
- Status: Active
- Added: 2026-12-29
- Rule: Reminders are sent only for the first day.
- Why: Members who take part already know that it continues.

### ANN-012: What a reminder contains
- Status: Active
- Added: 2026-12-29
- Rule: A reminder shows how soon the event is, the title, weekday, date, start and end time if there are any, and the place if there is one.
- Why: Members must understand it without looking anything up.

### ANN-013: The LLM words the reminders
- Status: Active
- Added: 2026-12-30
- Rule: The bot has the LLM word the reminder in Swedish, using only the stored facts of the event. The reminder is always sent: if the LLM has not answered within the configured time, or the text is missing or wrong facts, or is longer than the configured maximum, the bot sends the standard template instead. The time limit and the maximum length are settings, never fixed in code.
- Why: Members get a reminder even when the LLM is slow or wrong, and the facts stay exact (ANN-006).

### ANN-014: Event name on recorded sent reminders
- Status: Active
- Added: 2026-12-31
- Rule: Every recorded sent reminder stores the name (title) of the event together with it.
- Why: The owner must be able to see what the reminder was about without matching event IDs against the calendar.

## Retired rules
