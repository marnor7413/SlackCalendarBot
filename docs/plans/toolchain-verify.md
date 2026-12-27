# Plan — toolchain verification (throwaway PR)

Branch: `chore/toolchain-verify` (from `origin/develop`). Throwaway task to verify the tool chain; the pull request is closed without merging. No ADR.

## Phases

- [x] 1. Solution scaffolding — `SlackCalendarBot.slnx` with exactly two projects (`src/SlackCalendarBot.Domain`, `tests/SlackCalendarBot.Domain.Tests`), shared build props, README dev section.
  - Verification: `dotnet build` succeeds with no warnings. (Passed. `dotnet test` verified with a temporary probe test that runs and passes; with zero tests the xunit v3 runner correctly exits non-zero — the test project will be green in Phase 2.)
  - Commit: `chore: add solution with two starter projects`
- [x] 2. `EventTitle` + tests — sealed `record` with validating constructor (trims input, rejects null/empty/whitespace-only), xUnit v3 coverage.
  - Verification: `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` all pass. (Passed: 0 warnings; 5/5 tests green; format clean. Also required a `ProjectReference` from the test project to `Domain` — missing in Phase 1.)
  - Commit: `feat: add EventTitle value object with tests`
- [ ] 3. Push + pull request — final commit deleting this plan file, push branch, `gh pr create --base develop`.
  - Verification: PR URL reported; `gh pr view` shows base `develop`.

## Status
- Last completed phase: Phase 2 (committed)
- Next step: Phase 3 — delete plan file, push branch, open PR against `develop`
- Open questions: none

### Notes
- Toolchain: .NET SDK 10.0.116 / runtime 10.0.16, xunit.v3 3.2.2 (Microsoft Testing Platform v1 runner).
- `dotnet test` on .NET 10 uses the MTP runner. The .slnx solution and test csproj needed `TestingPlatformDotnetTestSupport=true` set for `dotnet test` to locate the MTP runner.
