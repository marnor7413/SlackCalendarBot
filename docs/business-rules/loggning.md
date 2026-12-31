# Business rules: Logging

Recording what happens when the bot runs.

## Current rules

### LOG-001: What the log contains
- Status: Active
- Added: 2026-12-31
- Rule: Every log entry states when it happened, what happened, and when it failed, why. The log never contains message text written by members, and never secrets or passwords.
- Why: The owner should be able to see what the bot is doing, without members' messages ending up in a stored log.

### LOG-002: Owner-controlled log level
- Status: Active
- Added: 2026-12-31
- Rule: What gets written to the log is decided by a log level the owner can change at any time, without code changes and without restarting the bot. The default is warnings and errors.
- Why: The owner decides how much the bot records, and can change the mind when something goes wrong.

## Retired rules
