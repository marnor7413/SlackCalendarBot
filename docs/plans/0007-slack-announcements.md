# Plan: Build the Reminders

This task implements the logic for identifying and sending calendar event reminders to Slack, ensuring no duplicates and correct timing across different types of reminders. It implements ANN-001 to ANN-006 and ANN-009 to ANN-012. ANN-007 and ANN-008 are out of scope.

## Phases

- [x] 1. Business Rules
    - Goal: Formalize and activate reminder rules.
    - Affected files: `src/SlackCalendarBot/docs/business-rules/announcements.md`.
    - Verification: Rules ANN-009 to ANN-012 are present, Active, and match requirements.
    - Status: Confirmed as already completed.

- [x] 2. Decide which reminders are due
    - Goal: Implement the core logic for identifying which events need reminders as a pure application slice.
    - Affected files: `src/SlackCalendarBot/src/SlackCalendarBot.Application/Features/AnnounceUpcomingEvents/`.
    - Verification: Unit tests covering all listed scenarios:
        - SevenDays (D-7, 09:00 - midnight)
        - DayBefore (D-1, 09:00 - midnight)
        - OneHour (Timed event, <= 60min left)
        - Late events (D-6 to D-2, and Day D)
        - Priority: OneHour chosen first
        - Once per event ID and start (ANN-005)
        - No reminder for timed event that has started
        - Ignore cancelled events
        - Use `Created` field for Late logic
    - Constraint: Use `TimeProvider`. No calls to Slack or Google.

- [x] 3. Database Persistence
    - Goal: Use SQL Server to track sent reminders to prevent duplicates and handle missed reminders.
    - Affected files: `src/SlackCalendarBot/src/SlackCalendarBot.Infrastructure/`, `src/SlackCalendarBot/src/SlackCalendarBot.Application/Abstractions/`, `src/SlackCalendarBot/tests/SlackCalendarBot.Infrastructure.Tests/`.
    - Requirements:
        - Packages: `Microsoft.EntityFrameworkCore.SqlServer` 10.x, `Microsoft.EntityFrameworkCore.Design` 10.x, `Testcontainers.MsSql`.
        - Table `scb.SentReminders`: event ID, start (text), type, status (Pending/Sent), time UTC.
        - Index: Unique on event ID, start, and type. Collation `Latin1_General_100_BIN2`.
        - Workflow: Save Pending $\rightarrow$ Send $\rightarrow$ Mark Sent.
        - Error handling: Remove row on Slack error; keep Pending on timeout/unknown.
        - Configuration: `ConnectionStrings:SlackCalendarBot`, validated at startup.
    - Verification: Migration created. Integration tests using `mcr.microsoft.com/mssql/server:2022-CU14-ubuntu-22.04` skip locally and pass in GitHub Actions.
      - Fix (2026-12-30): `MsSqlTestBase` built the Testcontainers container in its constructor, so `Build()` validated Docker before the `RUN_DATABASE_TESTS` check could run. The 7 tests failed instead of skipping on machines without Docker. The container is now built in `InitializeAsync()`, after the skip check. Verified locally: 74 total, 0 failed, 7 skipped.

- [ ] 4. Slack messaging and background service
    - Goal: Implement scheduling and formatting of reminders.
    - Affected files: `src/SlackCalendarBot/src/SlackCalendarBot.Host/`, `src/SlackCalendarBot/src/SlackCalendarBot.Infrastructure/Slack/`, `src/SlackCalendarBot/README.md`.
    - Requirements:
        - `BackgroundService` running at :00, :20, :40 and startup.
        - Config: `Announcements:PollInterval` (default 00:20:00) and `Slack:ChannelId`.
        - Range: Next 8 days, all pages.
        - Formatting: `SlackNet.Blocks` plain text for calendar data. Fallback text set.
        - Swedish localization for weekdays/months.
        - Logging: Event ID and type only.
    - Verification: 
        - Unit tests for block construction and formatting.
        - Worker cycle verified (mocked boundaries).
        - README.md updated with config and migration steps.

## Status
- Last completed phase: 3 (skip behavior verified locally 2026-12-30, after the MsSqlTestBase fix).
- Next Step: Phase 4 - Slack messaging and background service. Work in progress, uncommitted; Host project does not compile yet (`ReminderBackgroundService` references a missing `ICalendarClient` and `Reminders` does not exist on the response type).
- Open: full-solution `dotnet format --verify-no-changes` fails on pre-existing xUnit1051 violations in `SentReminderRepositoryTests.cs`; CI path with `RUN_DATABASE_TESTS="true"` not verified locally (no Docker).
