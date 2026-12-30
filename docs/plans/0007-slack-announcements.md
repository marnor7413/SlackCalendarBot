# Plan: Build the Reminders

This task implements the logic for identifying and sending calendar event reminders to Slack, ensuring no duplicates and correct timing across different types of reminders. It implements ANN-001 to ANN-013.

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

- [x] 4. Registration deadline on events (CAL-011, ANN-007, ANN-008)
    - Goal: An event can carry a registration deadline. It is stored on the event, written to the calendar as the description line `Anmälan senast <datum>`, and read back when events are listed.
    - Affected files: `src/SlackCalendarBot.Domain/Events/CalendarEvent.cs` and `NewEvent.cs` (new `RegistrationDeadline`), `src/SlackCalendarBot.Domain/Announcements/ReminderType.cs` (new registration reminder type), `src/SlackCalendarBot.Application/Features/CreateCalendarEvent/`, `src/SlackCalendarBot.Infrastructure/Calendars/EventCreationParser.cs` and `EventListParser.cs`, Host event request model, `tests/SlackCalendarBot.Domain.Tests`, `tests/SlackCalendarBot.Application.Tests`.
    - Rules: The deadline belongs to the event and is not its own calendar event (CAL-011). The bot records it only when the member mentions registering, and asks for the date when the mention has none (CAL-007). Storage convention to record in `calendar.md` with this phase: the deadline is stored and shown in the event description as `Anmälan senast <datum>`.
    - Verification: Unit tests — parse with and without the line, malformed line ignored, created event carries the line, `NewEvent` accepts the deadline, list flow returns it; build + tests + format green.
- [x] 5. Registration reminders are due (ANN-008, ANN-010)
    - Goal: The due-reminder slice also returns registration reminders: due at 09:00 Swedish time 7 days before the deadline and on the deadline day.
    - Affected files: `src/SlackCalendarBot.Application/Features/AnnounceUpcomingEvents/`, `tests/SlackCalendarBot.Application.Tests`.
    - Rules: Never twice (ANN-004). A moved deadline gets new reminders (ANN-005). A missed one retries on the same due day (ANN-010). No reminder without a deadline, none for cancelled events (ANN-005).
    - Storage: Both due days key on the deadline date, so Phase 3's unique index `(event, start, type)` gives two distinct rows with no schema change.
    - Verification: Unit tests for the listed scenarios (`TimeProvider`-driven, DST-safe); build + tests + format green.
- [x] 6. Reminder text composer (ANN-013, ANN-006)
    - Goal: The local LLM writes the Swedish reminder text, with the fixed templates as the guaranteed fallback.
    - Affected files: `src/SlackCalendarBot.Application/Features/AnnounceUpcomingEvents/` (composer interface, validation, fallback), new `src/SlackCalendarBot.Infrastructure/Llm/`, `Directory.Packages.props`, Host options, `tests/SlackCalendarBot.Application.Tests`, `tests/SlackCalendarBot.Infrastructure.Tests`, `README.md`.
    - Implementation:
        - Packages (decided 2026-12-30): `Microsoft.Agents.AI` 1.29.0 (MIT) — `AIAgent` with tool calls via `AIFunctionFactory`; `Microsoft.Agents.AI.OpenAI` 1.29.0 (MIT) — `IChatClient` against Ollama's OpenAI-compatible `/v1` endpoint (the owner's tested setup in `MicrosoftAgentFrameworkChat`). Initially approved `Microsoft.Extensions.AI.Ollama` dropped: deprecated, preview-only, no stable release.
        - The agent gets a `get_event_facts` tool that returns the stored facts (title, date, time, place, deadline) and is instructed to use only those (ANN-006).
        - Config (strongly typed options, validated at start; ANN-013): `Llm:Endpoint`, `Llm:Model`, `Llm:Timeout` (default 00:00:30), `Llm:MaxCharacters` (default 300).
        - Validation: the text contains the exact title, the Swedish weekday and date, the time if any, the place if any, and the deadline for registration reminders. On missing or wrong facts, empty answer, timeout or over length: the standard template is sent instead.
        - Fallback templates (approved 2026-12-30) — Swedish weekday + short month, e.g. "lördag 3 jan"; times "kl. HH:MM–HH:MM"; place last:
            - 7 days: `Påminnelse: <titel> om sju dagar — <vardag> <d mm>[, kl. HH:MM–HH:MM][, <plats>]`
            - Day before: `Påminnelse: <titel> imorgon — <vardag> <d mm>[, kl. HH:MM–HH:MM][, <plats>]`
            - Late, same day: `Påminnelse: <titel> i dag — <vardag> <d mm>[, kl. HH:MM–HH:MM][, <plats>]`
            - One hour before: `Påminnelse: <titel> om en timme — <vardag> <d mm>, kl. HH:MM`
            - Registration, 7 days before: `Påminnelse: anmäl dig till <titel> — sista dag <vardag> <d mm>`
            - Registration, deadline day: `Påminnelse: sista dagen att anmäla sig till <titel> — <vardag> <d mm>`
    - Verification: Unit tests — valid text accepted; missing title/date/time/place, empty answer, timeout, over length all fall back; config validation at start; build + tests + format green.
- [x] 7. Worker, Slack delivery, wiring (ANN-001, ANN-002, ANN-004, ANN-010)
    - Goal: A `BackgroundService` runs at startup and every `Announcements:PollInterval` (default 00:20:00): list events, run the due slice, and for each due reminder save Pending, compose the text, send it to the appointed channel and mark Sent.
    - Affected files: `src/SlackCalendarBot.Host/` (worker, `Program.cs`), `README.md`, `tests/SlackCalendarBot.Application.Tests`.
    - Implementation:
        - Range: now to now + `Announcements:PreviewDays` (default 28), all pages — wider than the event window, because registration deadlines can fall before the event itself (ANN-007/ANN-008).
        - Channel: `Slack:ChannelId`, already `ISlackConfiguration.AppointedChannelId`.
        - Delivery errors: definite Slack error removes the Pending row (retry same due day per ANN-010); unknown outcome keeps it Pending and it is never resent (ANN-010).
        - LLM output is untrusted input: validated before sending (ANN-013).
        - Logging: event ID and reminder type only.
    - Verification: Worker cycle tests (full cycle: list window, due slice, Pending → compose → send → Sent; Slack error path; unknown-outcome path; the never-resent invariant); build + tests + format green; README lists the new config keys.

## Status
- Last completed phase: 7, closed 2026-12-30. `feat/slack-announcements` at `3d3aeaf`: build 0 warnings; 209 total, 0 failed, 7 skipped (Docker tests); `dotnet format --verify-no-changes` clean.
    - Shipped in eight steps: the Slack send boundary in the application slice `0ae473d`; the wrap of definite Slack send failures, whose row is removed so ANN-010 retries the reminder on the same due day `b666956`; sending through `ISlackClient` `0a74309`; `Announcements` options with start-time validation `f784186`; the send cycle Pending → compose → send → Sent `1f4e600`; cancellation propagated from the send loop `0152bc6`; the cycle tests (7) `9b749cd`; the `AnnouncementsWorker` background service — one cycle at startup, then every `Announcements:PollInterval`, its own DI scope per cycle, a failed cycle logged and retried at the next poll, quiet on shutdown — `8dae01a`. The `Announcements` README keys in `b1cf8d9`.
    - Known gap: the thin `AnnouncementsWorker` loop has no dedicated unit test; the cycle it drives is fully covered by `SendAnnouncementsTests`.
    - Phase 7 journal entries are at `755af2e`, `ebd3afe`, `c80fa72` and `193c031`; the stray `\n` was removed with owner approval in `3d3aeaf`.
- Last completed phase: 6, closed 2026-12-30. `feat/slack-announcements` at `3298785` (code), configuration shipped in `a817a6b` and this entry in the closing commit: build 0 warnings; 190 total, 0 failed, 7 skipped (Docker tests); `dotnet format --verify-no-changes` clean.
    - Shipped in six steps: packages `844548a`; options and start-time validation `bd125a0`; application slice with `ReminderFacts`, approved templates and `ReminderTextValidator` `7ba1ff2`; composer and DI over the Agent Framework bridge (`AsAIAgent` + `get_event_facts` tool) `75311b4`; composer tests over a fake `IChatClient` `3298785`; `Llm` configuration section and README in `a817a6b`.
    - De-risking probe against the installed packages passed before the composer was written: final text from `AgentResponse.Text`, exactly two `GetResponseAsync` calls, tool present in options, tool result in call-2 history. The agent-path decision and the package choice are recorded in the implementation section above.
- Last completed phase: 5, closed 2026-12-30. `feat/slack-announcements` at `7ed3d81`: build 0 warnings; 149 total, 0 failed, 7 skipped (Docker tests); `dotnet format --verify-no-changes` clean.
    - Three open design points, resolved without further questions: the 09:00 check is evaluated in the event's start time zone, consistent with the existing due logic (fallback `"UTC"`); registration reminders are their own pass, not gated by the one-reminder-per-event priority (ANN-007/ANN-008 allow a due registration reminder on a day with an event reminder), with per-type dedup in the sent history (ANN-004); dedup is keyed on the deadline date plus type, per the phase storage requirement.
- Phase 4 closed 2026-12-30. `feat/slack-announcements` at `3242b94`: build 0 warnings; 135 total, 0 failed, 7 skipped (Docker tests); `dotnet format --verify-no-changes` clean.
    - Shipped in three steps: `RegistrationDeadline` on the event model and through the create flow (`6752d99`), the deadline written to the calendar as the `Anmälan senast <YYYY-MM-DD>` description line (`8b65cc3`), read back from the description by the create and list parsers via the shared `RegistrationDeadlineParser` (`3242b94`). The storage convention is recorded at CAL-011 in `docs/business-rules/calendar.md`.
- 2026-12-30: owner approved the phase 4–7 spec, answering requirements questions Q1–Q5: ANN-007/ANN-008 in scope (ANN-008 activated), reminders worded by the LLM (new ANN-013, timeout and max length configurable), the deadline stored in the event description (CAL-011 convention), composer built on the Microsoft Agent Framework with tool calls against local Ollama.
- The earlier Phase 4 work in progress was **permanently deleted** on owner request (stash dropped as `d391cfc9`, `/tmp` backup removed, 2026-12-30). That code is gone and not recoverable; do not treat any description of the deleted WIP as a design precedent.
- Next step: all plan phases complete. For the owner: run the host for the live check (real LLM wording and real Slack delivery, see the note below), then decide what happens next with the branch — it is not yet proposed as a pull request.
    - Open questions: none blocking. The only outstanding behavior check is the live end-to-end run of the announcements feature.
- Not verifiable locally: real LLM wording quality (tests use a fake `IChatClient`) and real Slack channel delivery; Docker-backed tests skip locally and pass in CI.
