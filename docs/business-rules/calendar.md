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

### CAL-003: Events can be created outside the bot
- Status: Active
- Added: 2026-12-28
- Rule: People can also add events directly in the calendar, for example from their phones. The bot treats these events the same as events it has created.
- Why: The calendar is shared, and Slack is not the only way to add events.

## Retired rules
