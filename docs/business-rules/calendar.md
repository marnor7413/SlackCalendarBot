# Business rules: Calendar

Reading and creating calendar events.

## Current rules

### CAL-001: Events are created from a Slack dialogue
- Status: Active
- Added: 2026-12-28
- Rule: The bot creates calendar events based on a dialogue with people in Slack.
- Why: The housing association has no process or good solution today for keeping track of shared events, such as the annual general meeting or garage cleaning day. People keep track themselves or ask in Slack, or the board posts reminders there. Creating events through a dialogue in Slack collects them in one calendar, using the tool people already use.

### CAL-002: The bot never shares the calendar or invites people
- Status: Active
- Added: 2026-12-28
- Rule: The bot never shares the calendar or invites people to it.
- Why: The calendar is private to its owner.

### CAL-004: Slack is the only way in for members
- Status: Active
- Added: 2026-12-29
- Rule: The calendar is private to its owner. Members create events only through the bot in Slack.
- Why: One way in keeps the solution simple, and lets the bot control who may change an event.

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

### CAL-011: An event can have a registration deadline
- Status: Active
- Added: 2026-12-28
- Rule: An event can have a last day for registration. It belongs to the event and is not a calendar event of its own.
- Why: Some events, such as the annual general meeting, require registration.
- Storage (2026-12-30): Calendars have no deadline field, so it is stored as the description line `Anmälan senast <YYYY-MM-DD>`, appended to any existing description. A missing or malformed line means the event has no deadline.

### CAL-012: Only the creator or the admin can change an event
- Status: Active
- Added: 2026-12-29
- Rule: Everyone in Slack can create events. Only the member who created an event, or the appointed admin, can change or delete it.
- Why: Prevents events from being moved back and forth.

### CAL-013: Others can request a change
- Status: Active
- Added: 2026-12-29
- Rule: If someone else wants to change or delete an event, the bot asks the creator in a private message with the buttons Yes and No. The change is made only after Yes. The person who asked is told the outcome.
- Why: The creator knows why the event is planned the way it is.

### CAL-014: Everything that happens to an event can be traced
- Status: Active
- Added: 2026-12-29
- Rule: Every creation, change, deletion, request and answer is logged with time, person and what changed. The log is written by code, never by the LLM, and remains after the event is deleted.
- Why: It must be possible to find out for certain what happened.

### CAL-015: Conversations are not stored
- Status: Active
- Added: 2026-12-29
- Rule: The bot stores what happened to events, not what members wrote to it.
- Why: Members may mention private matters.

### CAL-016: When the creator does not answer
- Status: Active
- Added: 2026-12-29
- Rule: If the creator has not answered within 24 hours, the admin is asked too. The first answer counts.
- Why: The creator may be away or have moved.

### CAL-017: Events without a known creator
- Status: Active
- Added: 2026-12-29
- Rule: Events added directly in the calendar belong to the admin.
- Why: Someone must be able to answer requests about them.

### CAL-018: When nobody answers
- Status: Active
- Added: 2026-12-29
- Rule: If neither the creator nor the admin has answered before the event starts, the event is left unchanged and the person who asked is told.
- Why: No answer must never be treated as a yes.

## Retired rules

### CAL-003: Events can be created outside the bot
- Status: Retired
- Added: 2026-12-28
- Rule: People can also add events directly in the calendar, for example from their phones. The bot treats these events the same as events it has created.
- Why: The calendar is shared, and Slack is not the only way to add events.
- Retired: 2026-12-28
- Reason: The calendar is no longer shared, to keep the solution simple. Google may also require the owner to approve changes that the bot makes in a shared calendar. This has not been tested.
- Replaced by: CAL-004

### CAL-009: Everyone in Slack can create, change and delete events
- Status: Retired
- Added: 2026-12-28
- Rule: Every member of the Slack workspace can create, change and delete events through the bot. There are no roles.
- Why: Keeps it simple for now. CAL-010 makes it possible to follow up.
- Retired: 2026-12-29
- Reason: Events could be moved back and forth by different people. Replaced by: CAL-012

### CAL-010: Every change can be traced
- Status: Retired
- Added: 2026-12-28
- Rule: For every event that is created, changed or deleted through the bot, it is recorded who did it, when, and what changed. The history remains after the event is deleted.
- Why: Everyone can change events, so it must be possible to follow up.
- Retired: 2026-12-29
- Reason: Requests and answers must be traceable too. Replaced by: CAL-014
