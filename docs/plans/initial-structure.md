# Initial project structure

Branch: `chore/initial-structure` (from `origin/develop`).

Task: add the `dotnet test` requirement to the Testing section of `AGENTS.md` and create the initial solution, projects and shared build files.

## Phases

- [x] Phase 1 — Add the test-project requirement to `AGENTS.md`
  - Verification: `git diff` shows only the one new bullet, worded exactly as requested; the three gate commands are run and their results reported.
- [x] Phase 2 — Scaffold `SlackCalendarBot.slnx`, `Directory.Build.props`, `Directory.Packages.props`, the four `src` projects, the three test projects (references per the AGENTS.md table) and a minimal `Program.cs` in Host; remove stale untracked `bin`/`obj` output
  - Verification: `dotnet build`, `dotnet test` and `dotnet format --verify-no-changes` all succeed with zero warnings; the reference table in AGENTS.md matches the created projects.
- [ ] Phase 3 — Update `README.md` (repository layout, gate commands), tick checkboxes, run the gate, commit, delete this plan file, push the branch, open the PR against `develop`
  - Verification: gate succeeds in the final tree; the PR targets `develop` only; the plan file is removed in the final commit.

## Status

- Last completed phase: Phase 2 — scaffold created: `SlackCalendarBot.slnx`, `Directory.Build.props`, `Directory.Packages.props` (xunit.v3 3.2.2, NSubstitute 6.2.0, AutoFixture 4.18.1), four src projects with references per the AGENTS.md table, three test projects with `OutputType` Exe / `IsTestProject` / `TestingPlatformDotnetTestSupport`, placeholder smoke tests (xunit v3 fails a run with zero tests), stale `bin`/`obj` removed. Gate: `dotnet build` 0 warnings/0 errors, `dotnet test` 1 passed per project, `dotnet format --verify-no-changes` clean.
- Next step: Phase 3 — README update, final gate, commit, push, PR against `develop`.
- Open questions: hosting framework for Host (console worker vs ASP.NET endpoints) and the `Microsoft.Extensions.Hosting` dependency are deferred to the first Host feature; an ADR may be required for that choice. Placeholder smoke tests are expected to be replaced by real tests as features land.
