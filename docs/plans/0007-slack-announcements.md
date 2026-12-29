# Plan: Build the Reminders

This task implements the logic for identifying and sending calendar event reminders to Slack, ensuring no duplicates and correct timing across different types of reminders.

## Phases

- [x] 1. Business Rules
    - Goal: Update the a-priori business rules to reflect the new requirements.
    - Affected files: `docs/business-rules/announcements.md`.
    - Verification: The file contains the four new rules (ANN-009 to ANN-012) correctly defined as Active.

- [ ] 2. Decide Which Reminders Are Due
    - Goal: Implement the core logic for identifying which events need reminders.
    - Affected files: `src/SlackCalendarBot.Application/Features/AnnounceUpcomingEvents/`, `src/SlackCalendarBot.Application/Abstractions/ICalendarClient.cs`.
    - Verification: Unit tests covering all listed scenarios (timing, late events, first-day only, OneHour precedence, etc.) using `TimeProvider`. Tests must not call Google or Slack.

- [ ] 3. Database Persistence
    - Goal: Implement the persistence layer using SQL Server to track sent reminders.
    - Affected files: `src/SlackCalendarBot.Infrastructure/Persistence/`, `src/SlackCalendarBot.Host/Program.cs`, `tests/SlackCalendarBot.Infrastructure.Tests/`.
    - Verification: Migration is generated. DB tests pass in GitHub Actions (reported as skipped locally).

- [ ] 4. Slack Messaging & Background Service
    - Goal: Implement the scheduling and the delivery of reminders to Slack.
    - Affected files: `src/SlackCalendarBot.Host/Workers/AnnouncementWorker.cs`, `src/SlackCalendarBot.Infrastructure/Slack/SlackClient.cs`, `src/SlackCalendarBot.Host/Program.cs`, `README.md`.
    - Verification: Tests for block construction and Swedish formatting. Worker triggers the application slice at the requested intervals.

## Status
- Current Phase: 2
- Next Step: Implement the logic for identifying due reminders in `src/SlackCalendarBot.Application/Features/AnnounceUpcomingEvents/`.
