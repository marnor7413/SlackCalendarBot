# Plan: retire CAL-003

Branch: `feat/update-business-rules-docs`

Retire CAL-003 ("Events can be created outside the bot"). The calendar will be
locked to bot-only changes: direct edits in Google cause permission problems,
in particular the owner having to confirm every deleted event, and owner
ownership keeps Google permission handling simpler. The owner will investigate
whether that premise holds and re-activate the rule if it does not.

Documentation only — no code changes.

## Status

- Last completed: Phase 2 (gates, commit, push)
- Next step: none — plan complete. CAL-003 retired on `feat/update-business-rules-docs`.
- Open questions: none

## Phases

- [x] **Phase 1 — calendar.md:** move CAL-003 to `## Retired rules` with
      `Status: Retired`, `Retired: 2026-12-28`, `Reason:` and a `Note:`
      recording the premise verification.
      Verify: CAL-003 under `## Retired rules` with correct fields; all other
      rules untouched.
- [x] **Phase 2 — gates, plan, commit, push:** run build + tests + format,
      update this plan, commit and push to the working branch.
      Verify: `dotnet build`, `dotnet test`,
      `dotnet format --verify-no-changes` all pass; `git push` succeeds.
