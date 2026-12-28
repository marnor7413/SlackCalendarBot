# 0003 — Vertical slices refactor and PR #8 docs

Branch: `chore/vertical-slices` (PR #8) · Base: `origin/develop` @ `169044d` · Started: 2026-12-28

## Goal

Combine Clean Architecture (project layout, unchanged) with vertical slices (folder grouping) in `AGENTS.md` and in the code layout. **Behavior must not change**: no C# namespace changes, no `using` changes, and test assertions stay identical.

Also, added on the PR #8 branch after the code work (docs only — no code changes): update `README.md` per the requirement list, and create `docs/evaluation.md` with the user-supplied verbatim content (no agent-authored assessments). No IP addresses, host names, user names, email addresses or calendar ids in either file. This work was previously recorded as a separate plan file (former 0004, deleted 2026-12-28) and consolidated into this file.

## Constraints

- **No C# namespace changes** in Application or Tests; folder locations only. (This kept the original constraint so no `using` lines needed editing.) **Superseded by the Phase 7 decision** (user approved 2026-12-28): slice-specific types get `…Features.<slice>` namespaces, and consumer `using`s are rewired accordingly.
- The two Application use cases share `ICalendarClient` for the same reason → it stays shared in `Ports/`, not duplicated per slice.
- Domain is not sliced. Infrastructure is already one folder per external system (`Calendars/`).
- The Host `Program.cs` freeze was **lifted by the user** to allow real slicing of the endpoints (no umbrella/delegating mapper). `Program.cs` may change only where it wires a slice: the single `app.MapCalendarEndpoints();` line is split into the two per-slice calls. No namespace changes are introduced for Host either → the endpoint classes stay in `SlackCalendarBot.Host.Extensions`, kept consistent with the Application folder-level approach, so `Program.cs` needs no new `using`s.
- No `.csproj`/`.slnx` changes needed (SDK projects glob `**/*.cs`).
- Baseline (2026-12-28, `develop` @ `169044d`): build 0 warnings, 35/35 tests pass, `dotnet format --verify-no-changes` clean.

## File-move map

| Current | Target |
|---|---|
| `src/SlackCalendarBot.Application/UseCases/ListCalendars.cs` | `src/SlackCalendarBot.Application/Features/ListCalendars/ListCalendars.cs` |
| `src/SlackCalendarBot.Application/UseCases/ListUpcomingEvents.cs` | `src/SlackCalendarBot.Application/Features/ListUpcomingEvents/ListUpcomingEvents.cs` |
| `tests/SlackCalendarBot.Application.Tests/ListCalendarsTests.cs` | `tests/SlackCalendarBot.Application.Tests/Features/ListCalendars/ListCalendarsTests.cs` |
| `tests/SlackCalendarBot.Application.Tests/ListUpcomingEventsTests.cs` | `tests/SlackCalendarBot.Application.Tests/Features/ListUpcomingEvents/ListUpcomingEventsTests.cs` |

Host endpoints are split (not moved verbatim) — the `/calendars` and `/events` handlers are lifted out of `MapCalendarEndpoints` into new per-slice files, while health stays in `HealthEndpoints` (renamed from `AppEndpoints` in Phase 6):

| Current | Target |
|---|---|
| `src/SlackCalendarBot.Host/Extensions/AppEndpoints.cs` (the `/calendars` handler) | `src/SlackCalendarBot.Host/Features/ListCalendars/ListCalendarsEndpoints.cs` |
| `src/SlackCalendarBot.Host/Extensions/AppEndpoints.cs` (the `/events` handler) | `src/SlackCalendarBot.Host/Features/ListUpcomingEvents/ListUpcomingEventsEndpoints.cs` |
| `src/SlackCalendarBot.Host/Extensions/AppEndpoints.cs` (the health handler) | `src/SlackCalendarBot.Host/Extensions/HealthEndpoints.cs` (kept, health only; class renamed in Phase 6) |

Handler code (routes, `try`/`catch`, `ProblemDetails`) moves **byte-for-byte**; only the enclosing method/class and file change.

Unchanged: `Ports/ICalendarClient.cs`, all of Domain, all of Infrastructure, and the `Host/Calendars/` views. All of Application and its tests move as listed.

## Phases

- [x] **Phase 1 — Replace the AGENTS.md sections.** Replace old `## Architecture` (L10–19) and old `## Clean Architecture` (L102–126) with the new `## Architecture` section at the old Architecture's position. Affects: `AGENTS.md` only. Verification: `git diff --stat` shows only AGENTS.md changed; section text matches the approved wording; `dotnet build --no-restore` + `dotnet test --no-build` + `dotnet format --verify-no-changes` pass.
- [x] **Phase 2 — Move the Application use cases into slices.** The two `src/SlackCalendarBot.Application` renames above; zero content changes. Verification: `git status --porcelain` shows only two renames; build 0 warnings; 35/35 tests pass; format clean.
- [x] **Phase 3 — Mirror the test folders.** The two test renames above; zero content changes. Verification: only two renames; build 0 warnings; 35/35 tests pass; format clean.
- [x] **Phase 4 — Slice the Host endpoints per use case.** Split `MapCalendarEndpoints` into one endpoint class per slice (`ListCalendarsEndpoints`, `ListUpcomingEventsEndpoints`) under `Host/Features/<slice>/`, keep health in `AppEndpoints`, and replace `app.MapCalendarEndpoints();` in `Program.cs` with the two per-slice calls. Handler code moves verbatim; no new namespaces or `using`s added. Verification: build 0 warnings; 35/35 tests pass; `dotnet format --verify-no-changes` clean; `git diff --staged` shows only the two new files, the reduced `AppEndpoints.cs`, and the one replaced line in `Program.cs`.
- [x] **Phase 5 — Push and open PR.** Verification: `gh pr create --base develop` returns a PR URL and the branch is pushed. → PR **#8**: https://github.com/marnor7413/SlackCalendarBot/pull/8
- [x] **Phase 6 — Rename `AppEndpoints` to `HealthEndpoints`.** After PR #8 was opened, the user noted that once only the health route remains the `AppEndpoints` name misleads. Rename `Extensions/AppEndpoints.cs` → `Extensions/HealthEndpoints.cs` and the class `AppEndpoints` → `HealthEndpoints`; the `MapHealthEndpoints` method name and every call site are unchanged (no C# code referenced the class by name). Verification: no C# code references the old class name; build 0 warnings; 35/35 tests pass; `dotnet format --verify-no-changes` clean.

### Phase 7 scope (approved 2026-12-28)

The user chose **sliced namespaces everywhere** in Application and Host. Rule: every type that belongs to exactly one slice gets a `…Features.<slice>` namespace; shared types stay in shared namespaces. The `ICalendarClient` port is shared by both slices for the same reason, so it stays in `…Application.Ports` (zero Infrastructure changes). Decisions: `HealthEndpoints` keeps `…Host.Extensions` (it is not a slice); test class namespaces stay flat `…Application.Tests` (matches every test project here), only their `using`s change.

| Type | File (→ target) | Before → After |
|---|---|---|
| `ListCalendars` | `Application/Features/ListCalendars/` | `…Application.UseCases` → `…Application.Features.ListCalendars` |
| `ListUpcomingEvents` | `Application/Features/ListUpcomingEvents/` | `…Application.UseCases` → `…Application.Features.ListUpcomingEvents` |
| `ListCalendarsEndpoints` | `Host/Features/ListCalendars/` | `…Host.Extensions` → `…Host.Features.ListCalendars` |
| `ListUpcomingEventsEndpoints` | `Host/Features/ListUpcomingEvents/` | `…Host.Extensions` → `…Host.Features.ListUpcomingEvents` |
| `CalendarView` | `Host/Calendars/` → `Host/Features/ListCalendars/` | `…Host.Calendars` → `…Host.Features.ListCalendars` |
| `EventView` | `Host/Calendars/` → `Host/Features/ListUpcomingEvents/` | `…Host.Calendars` → `…Host.Features.ListUpcomingEvents` |
| `EventTimeView` | `Host/Calendars/` → `Host/Features/ListUpcomingEvents/` | `…Host.Calendars` → `…Host.Features.ListUpcomingEvents` |

Consumer rewiring: `Program.cs` (2 → 5 imports), both endpoint files (drop `UseCases` *and* `Host.Calendars`), both Application test files (`UseCases` → `Features.<slice>`). **C# name-resolution note (discovered while implementing):** inside `…Host.Features.ListCalendars` / `…Host.Features.ListUpcomingEvents` the simple names `ListCalendars` / `ListUpcomingEvents` (the Application use-case types) resolve to the *namespace member* of the enclosing `…Host.Features` scope before any `using` is consulted (CS0118). So the two `[FromServices]` parameter sites use the fully qualified `SlackCalendarBot.Application.Features.<slice>.<slice>` type instead of a `using`. 10 files total (2 Application, 3 views, 2 endpoints, `Program.cs`, 2 tests). `Host/Calendars/` becomes empty and is deleted.

- [x] **Phase 7 — Slice namespaces everywhere and move the single-consumer views.** Apply the type-namespace changes and `git mv` of the three views above, and rewire the 5 consumer files' `using`s. One atomic edit set (all-or-nothing to compile). Verification: build 0 warnings; 35/35 tests pass; `dotnet format --verify-no-changes` clean; `Host/Calendars/` directory gone; zero `Application.UseCases` / `Host.Calendars` references left in the repo.
- [x] **Phase 8 — Push and advance PR #8.** Verification: branch pushed, PR #8 head advances beyond `d2d9a04`, working tree clean.

### Phases 9–12 — README update and evaluation journal

Docs only, added on the PR #8 branch after the code work (formerly recorded as 0004, consolidated in 2026-12-28).

- [x] **Phase 9 — Verify README claims against code.** Cross-check the README's config keys, required flags, defaults, endpoints, JSON shapes and OAuth scopes against the repo (`CalendarOptions`, `ValidateOnStart`, `McpCalendarClient`, endpoints, `Program.cs`), confirm that no authentication is registered anywhere, and confirm the `list_events` default page size (100) from Google's MCP tool reference. Verification: all remaining claims confirmed accurate in code; one finding resolved — the bot sends no `pageSize`/`pageToken` and ignores `nextPageToken`, so `GET /events` returns the first page only (at most 100 events).
- [x] **Phase 10 — Update `README.md`.** Add "Why this project exists" after the introduction (housing association, agentic-coding evaluation goal, setup: OpenCode in a Proxmox VM, Ollama on an RTX 5090 (32 GB), `qwen3.8:27b` with 64000 tokens, link to `docs/evaluation.md`); add the missing required `Calendar:CalendarId` to both configuration examples; state the first-100-events behaviour explicitly; extend the sign-in text (browser needed, token directory copied into containers, protect it like a password); add an Authentication subsection (no auth, trusted-network warning); link `AGENTS.md` and `docs/business-rules/README.md`. Leave all other content unchanged. Verification: diff review shows only the required changes and nothing else modified; grep finds no IPs, emails or private addresses; both examples contain all four required keys.
- [x] **Phase 11 — Create `docs/evaluation.md`.** Exactly the user-supplied text: the six questions, the four pre-filled Actions rows (empty "Did it help?" column), the empty Observations / Model comparison / Instructions reflected tables, and the six empty Conclusions headings. No agent-authored content. Verification: line-by-line comparison against the user's spec — 62/62 lines identical, nothing added or removed.
- [x] **Phase 12 — Gates, commit, push.** Verification: `dotnet build --no-restore` with 0 warnings; `dotnet test --no-build` 35/35 pass; `dotnet format --verify-no-changes` clean; a `docs:` commit with a subject of at most 50 characters pushed to `chore/vertical-slices`, advancing PR #8.

## Status

- Last completed: **Phase 12 — complete.** Phases 1–8: vertical-slice refactor — Phase 7 applied slice namespaces across Application and Host and moved the three single-consumer views into their slices (`f6924d7`); push advanced PR #8. Phases 9–12: `README.md` updated and `docs/evaluation.md` created with the user-supplied content; the docs commit is pushed to `chore/vertical-slices`, advancing PR #8.
- Discrepancies found: both configuration examples omitted the required `Calendar:CalendarId` (the user-secrets example also omitted `Calendar:McpEndpoint`); the old README said sign-in is triggered by the first `GET /calendars`, while any authorized call to either endpoint can trigger it. Both fixed in the updated README.
- Definition of done: build 0 warnings, tests pass (35), `dotnet format --verify-no-changes` clean, dependencies still point inwards, nothing extraneous in the diff; for the docs phases: docs-only diff, no private identifiers in either file.
- Next step: **awaiting review/merge by the repository owner** (not merged per working rules).
- Open questions: none
