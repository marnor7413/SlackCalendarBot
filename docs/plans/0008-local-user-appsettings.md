# Plan: Local user settings file

Add an optional, never-committed local settings file per environment:
`appsettings.{environment}.user.json`, in the Host project folder beside
`appsettings.json`. Any key in it overrides `appsettings.{environment}.json`
and `appsettings.json`; environment variables still win. A corrupt file must
fail startup with an error that names the file.

Owner decisions:
- Work lands on the current branch (`feat/slack-announcements`), right after plan 0007.
- Phase 2 originally used the owner's inline snippet in `Program.cs`; the owner later
  asked to move it into the extension method in
  `Extensions/UserAppSettingsExtensions.cs`, leaving `Program.cs` clean.
- Phase 1 uses the owner's `csproj` item verbatim.
- Secrets handled by the owner outside the repository; never written to files,
  commits, logs.
- Owner verifies the live run himself; no new test project.

Verified against the installed .NET 10 SDK with a disposable probe app (outside
the repo) before planning:
- `AddJsonFile` after `WebApplication.CreateBuilder` + re-adding
  `AddEnvironmentVariables` + `AddCommandLine(args)` yields:
  command line > environment variables > user file > `appsettings.{Env}.json` >
  `appsettings.json`. (Confirmed by reading each key after each step.)
- A corrupt file, even with `optional: true`, throws
  `System.IO.InvalidDataException: Failed to load configuration from file
  '<path>'` at the `AddJsonFile` call — startup fails before
  `builder.Build()`, and the message already names the file. No wrapper needed.
- Under `dotnet run` the app's working directory is the project folder, so the
  relative file path resolves beside `appsettings.json`; the csproj item also
  guarantees a copy in the output folder for other launch modes.

## Phases

- [x] 1. Ignore the user file and ship it to the output folder
    - Goal: `.gitignore` excludes the pattern; the Host `csproj` copies the file
      to the output directory when present and never publishes it.
    - Affected files: `.gitignore`; `src/SlackCalendarBot.Host/SlackCalendarBot.Host.csproj`.
    - Verification:
      1. `git check-ignore -v src/SlackCalendarBot.Host/appsettings.Development.user.json`
         reports the new pattern.
      2. A temporary `appsettings.Development.user.json` ends up in
         `bin/Debug/net10.0/` after a build (then delete it).
      3. Build + tests + `dotnet format --verify-no-changes` pass.

- [x] 2. Load the user file in `Program.cs`
    - Goal: the user file is added as an optional, reload-on-change source after
      `appsettings.{Env}.json`; env vars and command line re-added afterwards so
      they still win. Corrupt file fails startup, naming the file.
    - Affected files:
      - `src/SlackCalendarBot.Host/Extensions/UserAppSettingsExtensions.cs` —
        `AddLocalUserAppSettings(builder, args)` adds the optional,
        reload-on-change `appsettings.{env}.user.json`, then re-adds
        `AddEnvironmentVariables()` and `AddCommandLine(args)` so they still win.
      - `src/SlackCalendarBot.Host/Program.cs` — one call after
        `WebApplication.CreateBuilder(args)`.
    - Verification: build + tests + `dotnet format --verify-no-changes` pass.
      Corrupt-file behavior already proven by the probe (above); live check in
      phase 4.

- [x] 3. Document it in the README
    - Goal: a "Local settings" section — file location, exact name under
      `dotnet run` (Development), never committed, override order (env vars and
      command line still win), corrupt-file behavior, and the note that a
      Production run expects `appsettings.Production.user.json`.
    - Affected files: `README.md`.
    - Verification: section reads correctly and matches phases 1–2.

- [x] 4. Live start (owner runs)
    - Goal: prove the override live and that the file is ignored by git.
    - Steps (by the owner, on `feat/slack-announcements`):
      1. Create `src/SlackCalendarBot.Host/appsettings.Development.user.json`:
         `{ "Logging": { "LogLevel": { "Default": "Debug" } } }` (and any local
         keys needed on this branch, e.g. `Llm.Model`, if not set elsewhere).
      2. `dotnet run --project src/SlackCalendarBot.Host` and expect the
         announcement worker cycles to log the Debug line
         `Listed N events from Google Calendar` — only visible when the
         override is active.
      3. Delete the file, restart, expect the Debug line to be gone.
      4. `git status` must not list the file.
    - Verification: owner reports the observed behavior.

## Status

- Last completed: phase 4 — plan closed.
- Next step: none. Owner confirmed the live start on 2026-12-30: the Debug
  announcement line appeared with the user file present, disappeared after
  deleting it, and `git status` stayed clean.
- Open questions: none.
