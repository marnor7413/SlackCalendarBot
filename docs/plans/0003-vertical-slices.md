# 0003 — Vertical slices refactor

Branch: `chore/vertical-slices` · Base: `origin/develop` @ `169044d` · Started: 2026-12-28

## Goal

Combine Clean Architecture (project layout, unchanged) with vertical slices (folder grouping) in `AGENTS.md` and in the code layout. **Behavior must not change**: no C# namespace changes, no `using` changes, and test assertions stay identical.

## Constraints

- `src/SlackCalendarBot.Host/Program.cs` is untouchable (user instruction). A `using` of a missing namespace is a compile error (CS0246), so every namespace Program.cs references must keep existing → **no namespace changes anywhere; only file locations may move.**
- The two Application use cases share `ICalendarClient` for the same reason → it stays shared in `Ports/`, not duplicated per slice.
- Domain is not sliced. Infrastructure is already one folder per external system (`Calendars/`). Host is thin (endpoints + frozen `Program.cs`). → only Application and its tests move.
- No `.csproj`/`.slnx` changes needed (SDK projects glob `**/*.cs`).
- Baseline (2026-12-28, `develop` @ `169044d`): build 0 warnings, 35/35 tests pass, `dotnet format --verify-no-changes` clean.

## File-move map

| Current | Target |
|---|---|
| `src/SlackCalendarBot.Application/UseCases/ListCalendars.cs` | `src/SlackCalendarBot.Application/Features/ListCalendars/ListCalendars.cs` |
| `src/SlackCalendarBot.Application/UseCases/ListUpcomingEvents.cs` | `src/SlackCalendarBot.Application/Features/ListUpcomingEvents/ListUpcomingEvents.cs` |
| `tests/SlackCalendarBot.Application.Tests/ListCalendarsTests.cs` | `tests/SlackCalendarBot.Application.Tests/Features/ListCalendars/ListCalendarsTests.cs` |
| `tests/SlackCalendarBot.Application.Tests/ListUpcomingEventsTests.cs` | `tests/SlackCalendarBot.Application.Tests/Features/ListUpcomingEvents/ListUpcomingEventsTests.cs` |

Unchanged: `Ports/ICalendarClient.cs`, all of Domain, Infrastructure and Host, and all other test projects.

## Phases

- [ ] **Phase 1 — Replace the AGENTS.md sections.** Replace old `## Architecture` (L10–19) and old `## Clean Architecture` (L102–126) with the new `## Architecture` section at the old Architecture's position. Affects: `AGENTS.md` only. Verification: `git diff --stat` shows only AGENTS.md changed; section text matches the approved wording; `dotnet build --no-restore` + `dotnet test --no-build` + `dotnet format --verify-no-changes` pass.
- [ ] **Phase 2 — Move the Application use cases into slices.** The two `src/SlackCalendarBot.Application` renames above; zero content changes. Verification: `git status --porcelain` shows only two renames; build 0 warnings; 35/35 tests pass; format clean.
- [ ] **Phase 3 — Mirror the test folders.** The two test renames above; zero content changes. Verification: only two renames; build 0 warnings; 35/35 tests pass; format clean.
- [ ] **Phase 4 — Push and open PR.** Verification: `gh pr create --base develop` returns a PR URL and the branch is pushed.

## Open questions

- Exact wording of the new `## Architecture` section: applies **verbatim** — the user's confirmation of the wording is required before Phase 1 is committed.
- Slice folder name `Features/<UseCaseName>/` is proposed; user may specify different names (purely structural — namespaces do not change either way).

## Status

- Last completed: none (branch created, plan saved)
- Next step: Phase 1, after the section wording is confirmed
- Open questions: see above
