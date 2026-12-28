# Plan 0002: Fetch upcoming events for a configured calendar

Fetch upcoming events from the calendar configured under `Calendar:CalendarId` using the same Google Calendar MCP integration (`list_events` tool) and expose them at `GET /events`. The existing `GET /calendars` flow (`list_calendars`, `CalendarListParser`, `McpCalendarClient.ListCalendarsAsync`) is **unchanged**. No new NuGet packages.

## Confirmed decisions

- Window: now → now + `Calendar:DaysAhead` days (default 30, minimum 1, configured per deployment).
- `Calendar:CalendarId` is **required at startup** — boot fails fast naming the missing key, same pattern as the existing `Calendar:` keys.
- Returned fields: `id`, `summary`, `description`, `location`, `status`, `start`, `end`.
- Status is returned, not filtered: `confirmed`, `tentative`, `cancelled` (missing → `confirmed`, the Google default).
- Recurring events are accepted as the tool reports them; no RRULE expansion.
- No pagination: rely on the tool's first page (up to 100 events); limitation documented in the README.
- All-day events: `EventTime(date, Time = null, TimeZone = null)` — `DateOnly` only, no time zone.
- Timed events: `EventTime(date, time, IANA time zone)` from the entry's `timeZone`, falling back to `Calendar:TimeZone`. Never a UTC offset, never the server time zone.
- Application stays package-free: the Host reads `CalendarOptions` and passes plain values to the use case (no `IOptions<T>` in Application).
- Phase 2 (port + use case) and phase 4 (MCP client + parser) are **merged into one phase**: the new port member breaks the `McpCalendarClient` compiland until the implementation lands, so they must be added together.
- Zone conversion uses the BCL (`TimeZoneInfo.FindSystemTimeZoneById` + `TimeZoneInfo.ConvertTime`) — IANA ids work natively on .NET on Linux; no package needed. Invalid zone → `InvalidTimeZoneException` → rethrown as `InvalidOperationException` → clean 500.

## Domain shape

```
Domain/Events/EventStatus.cs    enum EventStatus { Confirmed, Tentative, Cancelled }
Domain/Events/EventTime.cs      record EventTime(DateOnly Date, TimeOnly? Time, string? TimeZone)
Domain/Events/CalendarEvent.cs  Id, Summary, Description?, Location?, Status, Start, End
```

`GET /events` response item: `{ id, summary, description?, location?, status, start: { date, time?, timeZone? }, end: { date, time?, timeZone? } }` via an `EventView` record (status as a JSON string, no global converter changes).

## Phases

### 1. Domain event model

Goal: `EventStatus`, `EventTime`, `CalendarEvent` records in `src/SlackCalendarBot.Domain/Events/`. No logic, so no new tests (same as today's `Calendar`).

Files: `src/SlackCalendarBot.Domain/Events/EventStatus.cs`, `EventTime.cs`, `CalendarEvent.cs`.

- [x] Verify: `dotnet build --no-restore` clean; `dotnet format --verify-no-changes` passes.

### 2. Port + use case + `list_events` client + parser (merged)

Goal: `ICalendarClient.ListUpcomingEventsAsync(string calendarId, DateTimeOffset startUtc, DateTimeOffset endUtc, string timeZone, CancellationToken)`; use case `ListUpcomingEvents` (injects `TimeProvider`; window `now → now + daysAhead`; passes calendar id / horizon / zone through). `McpCalendarClient.ListUpcomingEventsAsync` converts the UTC window to local date-time strings in the given IANA zone (`TimeZoneInfo`, BCL) and calls the `list_events` tool with `calendarId`, `startTime`, `endTime`, `timeZone`. The shared "token → transport → `CallToolAsync`" sequence is extracted into one private helper used by both methods. New `EventListParser` maps `events[]` → `CalendarEvent`:

- `{ date }` → all-day `EventTime(DateOnly, null, null)`
- `{ dateTime, timeZone? }` → `DateOnly` + `TimeOnly` read from the entry's local fields + IANA zone from the entry, else the default-zone fallback
- `status` missing → `Confirmed`; unknown → entry skipped (same skip-unmappable-entry pattern as `CalendarListParser`)
- no `events` array / invalid JSON → `InvalidOperationException`
- invalid `timeZone` at call time → `InvalidOperationException` (endpoint turns it into a clean 500)

Files: `src/SlackCalendarBot.Application/Ports/ICalendarClient.cs`, `src/SlackCalendarBot.Application/UseCases/ListUpcomingEvents.cs`, `tests/SlackCalendarBot.Application.Tests/ListUpcomingEventsTests.cs` (faked TimeProvider; NSubstitute `ICalendarClient`: window math, argument fidelity), `src/SlackCalendarBot.Infrastructure/Calendars/EventListParser.cs`, `McpCalendarClient.cs`, `tests/SlackCalendarBot.Infrastructure.Tests/EventListParserTests.cs` (all-day; timed with offset; timed without offset → fallback zone; empty `timeZone` → fallback; status variants incl. unknown skipped; bad entries skipped; missing `events` throws; empty array; invalid JSON throws).

- [x] Verify: `dotnet build --no-restore` clean; `dotnet test --no-build` all pass (new + existing); `dotnet format --verify-no-changes` passes.

### 3. Options: `CalendarId` + `DaysAhead`

Goal: `CalendarOptions.CalendarId` (new required key via `MissingRequiredKeys()` → startup error naming `Calendar:CalendarId`) and `CalendarOptions.DaysAhead` (default 30, must be ≥ 1, same `PostConfigure` validation mechanism).

Files: `src/SlackCalendarBot.Infrastructure/Calendars/CalendarOptions.cs`, `ServiceCollectionExtensions.cs` (`PostConfigure`), `tests/SlackCalendarBot.Infrastructure.Tests/CalendarOptionsTests.cs` (missing `CalendarId` reported; `DaysAhead = 0` rejected).

Implementation: `CalendarId` joins `MissingRequiredKeys()`; `DaysAhead` (default 30, constant `MinDaysAhead = 1`) validated via a `DaysAheadIsValid` property checked in the existing `PostConfigure` block — invalid value fails startup with a message naming `Calendar:DaysAhead`.

Known behavior change: an app without `Calendar:CalendarId` set no longer starts (deliberate).

- [x] Verify: `dotnet build --no-restore` clean; `dotnet test --no-build` all pass (35/35); `dotnet format --verify-no-changes` passes.

### 4. Endpoint, configuration, docs

Goal: `GET /events` in `AppEndpoints.MapCalendarEndpoints` — reads `CalendarId`/`DaysAhead`/`TimeZone` from options, calls the use case, maps to `EventView`, same `InvalidOperationException` → 500 `ProblemDetails` pattern. Register `ListUpcomingEvents` scoped in `Program.cs`. `appsettings.json` gains `"CalendarId": ""`. README documents the endpoint, the two new/changed settings, and the 100-event first-page limitation.

Files: `src/SlackCalendarBot.Host/Extensions/AppEndpoints.cs`, `src/SlackCalendarBot.Host/Calendars/EventView.cs` + `EventTimeView.cs` (new), `Program.cs`, `appsettings.json`, `README.md`.

Implementation note: `Program.cs` also registers `TimeProvider` (`AddSingleton(TimeProvider.System)`) — .NET removes the implicit registration, and this is the first service that injects it. The `dotnet run` fail-fast check surfaced this as a startup crash before the options error; without the check the bug would only have appeared on the first real `GET /events` call.

- [x] Verify: `dotnet build --no-restore` clean (0 warnings); `dotnet test --no-build` all pass (35/35); `dotnet format --verify-no-changes` passes; `dotnet run` on this machine fails fast with the startup error naming `Calendar:CalendarId` (proves the fail-fast path without Google).

Implementation note: `StatusName` in `EventView` needed a throwing default arm — C# 14 flags a switch expression over an enum as not exhaustive (CS8524) even when every named member is covered; the `_ => throw` arm satisfies the AGENTS.md "defaults must throw" rule and silences the warning.

### 5. Live round-trip (Martin) + pull request

Goal: Martin sets `Calendar:CalendarId` (e.g. `marnor.onegroup@gmail.com` or the holiday-calendar id) + client secret on his machine, runs the app, calls `GET /events`, compares the real `list_events` response against `EventListParser`. If the real format differs, fix the parser (+ tests) in a new commit on this branch.

- [x] Verify: live `curl` returns expected events with correct all-day/timed shapes. Then full gate: `dotnet restore` → `dotnet build --no-restore` → `dotnet test --no-build` → `dotnet format --verify-no-changes`; `git push -u origin feat/upcoming-events`; `gh pr create --base develop`.

Live result (Martin's machine, 2026-12-28): timed events `Fira nyårsafton` (2026-12-31 18:30 → 2027-01-01 00:45 `Europe/Stockholm`) and `Hyr skidor` (2027-01-07 13:15–15:45) came back with `date` + `time` + `timeZone`, all-day `Test på heldagsevent` (2027-01-06) came back with `time: null`, `timeZone: null`. Status lowercase, `description`/`location` nullable — the parser needed no changes.

## Notes

- Endpoint registrations live in `AppEndpoints` under `src/SlackCalendarBot.Host/Extensions/` (`MapHealthEndpoints`, `MapCalendarEndpoints`) — moved out of `Program.cs` before phase 3, at the user's request. New endpoints (e.g. `GET /events` in phase 4) go in the `MapCalendarEndpoints` method.
- `test.runner` in `global.json` is `Microsoft.Testing.Platform` — no VSTest-specific flags for `dotnet test`.
- `McpCalendarClient` keeps the approved per-call sequence (token fetch + fresh MCP client per call) — see plan 0001, phase 7.
- MCP `list_events` reference: https://developers.google.com/workspace/calendar/api/v3/reference/mcp/tools_list/list_events — input `calendarId`, `startTime`, `endTime` (local, no offset), `timeZone` (IANA), defaults `pageSize 100`.
- Exact response shape will be confirmed in phase 5; parser is written against the documented format and unit-tested offline.

## Status

- Last completed phase: 5 — live round-trip passed on Martin's machine (timed + all-day shapes correct, parser unchanged), plan file updated to reflect the verified state.
- Next step: full gate + `git push` + `gh pr create --base develop`.
- Open questions: none. Note for future work: the docs say a timed event's `dateTime` "might be in a different display time zone" while the `timeZone` field carries the original zone — the live check only covered events stored in `Europe/Stockholm`; an event from a differently-zoned calendar was not tested.
