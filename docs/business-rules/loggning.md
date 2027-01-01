# Business rules: Logging

Recording what happens when the bot runs.

## Current rules

### LOG-001: What the log contains
- Status: Active
- Added: 2026-12-31
- Rule: Every log entry states when it happened, what happened, and when it failed, why. The log never contains message text written by members, and never secrets or passwords.
- Why: The owner should be able to see what the bot is doing, without members' messages ending up in a stored log.

### LOG-003: The log never records itself
- Status: Active
- Added: 2027-01-01
- Rule: The bookkeeping lines the log emits about itself, such as "Dropped N log line(s)", are always shown on the console and never written to the stored log.
- Why: On 2027-01-01, while the bot sat idle for around five minutes, such a line was stored again, and storing it re-triggered the same drop note, so a single line looped into hundreds of database accesses. Keeping the log's own lines out of the stored log stops the loop at its source, and the owner still sees the line on the console.

### LOG-004: Minimum stored log level is a configuration setting
- Status: Active
- Added: 2027-01-01
- Rule: The minimum level of the bot's own log lines that are stored in the database is set by the `LogSink:MinimumLevel` configuration option, defaulting to warnings and errors. The owner changes it by editing the configuration file, without a code change or a restart, and it stays independent of the console's log level.
- Why: It keeps the level next to the rest of the bot's configuration — versioned and reviewable — instead of in a database row the bot had to read on every batch, and lets the console and the stored log stay independent while still leaving the owner free to adjust how much is recorded.

## Retired rules

### LOG-002: Owner-controlled log level
- Status: Retired
- Added: 2026-12-31
- Rule: What gets written to the log is decided by a log level the owner can change at any time, without code changes and without restarting the bot. The default is warnings and errors.
- Why: The owner decides how much the bot records, and can change the mind when something goes wrong.
- Retired: 2027-01-01
- Reason: The level is no longer a database row the bot reads on every batch. It is now the `LogSink:MinimumLevel` configuration option: versioned next to the rest of the configuration, and independent of the console's level.
- Replaced by: LOG-004
