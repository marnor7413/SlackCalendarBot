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
- Status: Proposed
- Added: 2026-12-28
- Rule: 7 days before the deadline and on the deadline day, at 09:00 Swedish time.
- Why: Members need time to decide, and a last chance to register.

## Retired rules
