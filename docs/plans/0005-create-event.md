# Plan 0005 — feat/create-event

## Purpose
Implement `POST /events`: a temporary test endpoint for creating a single event in the
configured calendar via the Google Calendar MCP tool `create_event`. The (logic-free)
`CreateCalendarEvent` use case is the integration point that the later CAL-001 Slack
dialogue will reuse.

## Agreed decisions
1. **Failure answers travel as exceptions**, same pattern as `GET /events`:
   - `NewEventRejectedException` (Domain) → 400 ProblemDetails
   - `EventCreationRequiresApprovalException` (Application) → 502 ProblemDetails
   - `EventCreationOutcomeUnknownException` (Application) → 504 ProblemDetails
   - anything else → `InvalidOperationException` → 500, as today.
2. **Business rules live in a Domain value object** `NewEvent` (`src/SlackCalendarBot.Domain/Events/`):
   resolves the effective IANA time zone (missing → `Calendar:TimeZone`), enforces all
   400-rules plus CAL-008 using a passed-in `nowUtc` (never server zone), throws
   `NewEventRejectedException` on first violation.
3. **Timeout: 30 s via a linked `CancellationTokenSource`** in Infrastructure (the SDK
   `RequestOptions` has no per-request timeout). Time limit exceeded **or any HTTP-layer
   failure** (`HttpRequestException`) on `create_event` → outcome-unknown → 504 with
   "the event may have been created; check the calendar". The call is made exactly once;
   never retried.

## Confirmed `create_event` contract (MCP tool, Google Calendar)
Arguments: `calendarId`, `summary`, optional `description`, optional `location`,
`startTime`/`endTime` as local `yyyy-MM-ddTHH:mm:ss` (no offset, no `Z`), `timeZone`
**always set** (even for all-day, deliberately), `allDay` true only for all-day events
with `endTime` = day after last day, `notificationLevel: NONE`.
Never send `attendees`/`attendeeEmails`. Not idempotent. No automatic retry.

- -32021 (approval required by a person) → 502.
- timeout / lost connection → 504 "may have been created".
- other MCP/SDK errors → same 500 handling as `GET /events`.
- response: created `Event` object; return it 201 in `GET /events` format.

## Phases
- [x] **Phase 1 — Domain: `NewEvent` value object + rules.**
  New `src/SlackCalendarBot.Domain/Events/NewEvent.cs` and `NewEventRejectedException.cs`.
  Rules: blank summary; both timed or both all-day; effective zone (missing → fallback;
  explicit zones must match); valid IANA zone; local time exists (DST); `end` after
  `start`; CAL-008 — timed not already started at passed-in `nowUtc`, all-day not
  started before today in the effective zone.
  Domain tests: every rejection (named by scenario, CAL-008 in names), valid timed
  summer and winter time, valid all-day one-day and multi-day.
  ✔ verify: `dotnet build --no-restore`, `dotnet test --no-build`,
  `dotnet format --verify-no-changes`.
- [x] **Phase 2 — Application: `CreateCalendarEvent` + port method.**
  `ICalendarClient.CreateEventAsync(calendarId, NewEvent, ct)`; the two Application
  exceptions in `Abstractions/`; `Features/CreateCalendarEvent/CreateCalendarEvent.cs`
  (build `NewEvent`, delegate, propagate).
  Application tests: delegates valid event; no port call when invalid; approval and
  outcome-unknown propagate; port `Received(1)` even on failure (proves no retry).
  ✔ verify: build, tests, format.
- [x] **Phase 3 — Infrastructure: `create_event` call.**
  `McpCalendarClient.CreateEventAsync` builds the tool arguments per the contract above;
  internal guard with 30 s linked CTS and error classification (-32021 → approval;
  time limit → outcome-unknown; `HttpRequestException` → outcome-unknown; caller
  cancellation propagates untouched; everything else → `InvalidOperationException`).
  `callToolAsync` passes its `CancellationToken` through (currently dropped).
  `EventCreationParser` for the `Event` output (re-read doc schema first).
  Infrastructure tests for the guard: timeout → outcome-unknown and exactly one call;
  -32021 → approval; HTTP failure → outcome-unknown; caller cancellation passes through.
  ✔ verify: build, tests, format.
- [ ] **Phase 4 — Host: `POST /events` endpoint.**
  `Host/Features/CreateCalendarEvent/` endpoint binds
  `{summary, description, location, start:{date,time,timeZone}, end:{...}}`, returns 201
  with the created event as `EventView`; catches the three rule exceptions → 400 / 502 /
  504 ProblemDetails with the agreed messages; other → 500 as today. DI in `Program.cs`.
  ✔ verify: build, all tests, format.
- [ ] **Phase 5 — README + curl examples.**
  `POST /events` section (request shape, 400 rules incl. CAL-008, 201/400/502/504/500)
  and two Windows-cmd `curl` examples: one timed, one all-day, both with future start
  dates.
  ✔ verify: build, tests, format still green; curl commands reviewed.
- [ ] **Phase 6 — Final gate.**
  `dotnet build --no-restore`, `dotnet test --no-build`,
  `dotnet format --verify-no-changes`; commit and push; stop for the live Google test.
  ✔ verify: all three commands pass; work pushed.

## Constraints
- No new NuGet packages. No business-rule changes (CAL-008 already Active).
- No migrations. Windows-cmd curl commands at the end (one timed, one all-day,
  future dates). Stop after phase 6 for the user's live test against Google.

## Status
- Last completed phase: Phase 3 (Infrastructure: `McpCalendarClient.CreateEventAsync` builds
  the `create_event` arguments per the contract, 30 s linked CTS, error classification
  (-32021 → approval required; time limit exceeded or lost connection → outcome unknown;
  caller cancellation propagates), `CallToolAsync` passes the caller's
  `CancellationToken` through to the SDK and is the test seam; new `EventCreationParser`
  maps the single `Event` back into the domain and fails closed on anything unreadable.
  The two Application exceptions now carry the inner exception. 25 new tests: 11 client
  behavior/argument tests and 14 parser cases.)
  Build 0 warnings, 87/87 tests, format OK. Branch `feat/create-event` from `origin/develop` at `2c3856c`.
- Next step: Phase 4 (Host: `POST /events` endpoint + DI registration).
- Open questions: none.
