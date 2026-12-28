# Business rules: Calendar

Reading and creating calendar events.

## Current rules

### CAL-001: Events are created from a Slack dialogue
- Status: Active
- Added: 2026-12-28
- Rule: The bot creates calendar events based on a dialogue with people in Slack.
- Why: The housing association has no process or good solution today for keeping track of shared events, such as the annual general meeting or garage cleaning day. People keep track themselves or ask in Slack, or the board posts reminders there. Creating events through a dialogue in Slack collects them in one shared calendar, using the tool people already use.

### CAL-002: The bot never shares the calendar or invites people
- Status: Active
- Added: 2026-12-28
- Rule: The bot never shares the calendar or invites people to it.
- Why: The owner manages sharing manually.

### CAL-005: Members can ask about events
- Status: Active
- Added: 2026-12-28
- Rule: Members can ask the bot in Slack about upcoming events.
- Why: The calendar is private, so members cannot look there themselves.

### CAL-006: The member confirms before an event is created
- Status: Active
- Added: 2026-12-28
- Rule: The bot shows title, date, time and place, and creates the event only after the member has confirmed.
- Why: The LLM can misunderstand a message.

### CAL-007: The bot asks when something is unclear
- Status: Active
- Added: 2026-12-28
- Rule: If the title, date or time is missing or can be read in several ways, the bot asks. It never guesses.
- Why: A wrong date is worse than an extra question.

### CAL-008: No events in the past
- Status: Active
- Added: 2026-12-28
- Rule: The bot does not create events that have already started.
- Why: It is almost always a misinterpreted date.

### CAL-009: Everyone in Slack can create, change and delete events
- Status: Active
- Added: 2026-12-28
- Rule: Every member of the Slack workspace can create, change and delete events through the bot. There are no roles.
- Why: Keeps it simple for now. CAL-010 makes it possible to follow up.

### CAL-010: Every change can be traced
- Status: Active
- Added: 2026-12-28
- Rule: For every event that is created, changed or deleted through the bot, it is recorded who did it, when, and what changed. The history remains after the event is deleted.
- Why: Everyone can change events, so it must be possible to follow up.

### CAL-011: An event can have a registration deadline
- Status: Active
- Added: 2026-12-28
- Rule: An event can have a last day for registration. It belongs to the event and is not a calendar event of its own.
- Why: Some events, such as the annual general meeting, require registration.

### CAL-012: Only the bot can change events
- Status: Proposed
- Added: 2026-12-28
- Rule: Calendar events can only be created, changed and deleted through the bot. People do not edit the calendar directly.
- Why: Makes explicit the bot-only change that CAL-003 was retired for: direct edits in Google cause permission problems, in particular the owner having to confirm every deleted event.

## Retired rules

### CAL-003: Events can be created outside the bot
- Status: Retired
- Added: 2026-12-28
- Rule: People can also add events directly in the calendar, for example from their phones. The bot treats these events the same as events it has created.
- Why: The calendar is shared, and Slack is not the only way to add events.
- Retired: 2026-12-28
- Reason: The calendar is locked to bot-only changes. If members edit it directly in Google it causes permission problems — in particular, the owner has to confirm every deleted event. With the calendar owned by the owner, Google's permission handling is simpler.
- Note: The premise (Google permission problems) will be verified by the owner. If it proves not to be true, this rule will be re-activated.
