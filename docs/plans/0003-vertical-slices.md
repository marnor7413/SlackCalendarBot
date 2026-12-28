# 0003 — Vertical slices refactor

Branch: `chore/vertical-slices` · Base: `origin/develop` @ `169044d` · Started: 2026-12-28

## Goal

Combine Clean Architecture (project layout, unchanged) with vertical slices (folder grouping) in `AGENTS.md` and in the code layout. **Behavior must not change**: no C# namespace changes, no `using` changes, and test assertions stay identical.

## Constraints

- **No C# namespace changes** in Application or Tests; folder locations only. (This kept the original constraint so no `using` lines needed editing.)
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

## Status

- Last completed: **Phase 6 — complete.** `AppEndpoints` renamed to `HealthEndpoints` (file + class). PR #8 open against `develop`, awaiting review/merge by the repository owner.
- Definition of done: build 0 warnings, tests pass (35), `dotnet format --verify-no-changes` clean, dependencies still point inwards, nothing extraneous in the diff.
- Next step: **awaiting review/merge by the repository owner** (not merged per working rules).
- Open questions: none
