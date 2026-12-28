# 0004 — Update business rules docs

Branch: `feat/update-business-rules-docs` · Started: 2026-12-28

Add confirmed business rules to the docs, then two follow-up rule decisions on
the same branch: retire CAL-003 and add CAL-012 as Proposed. Documentation
only — no code, no other changes. All rule dates use 2026-12-28.

This file consolidates the former plan files 0005 (add rules), 0006 (retire
CAL-003) and 0007 (add CAL-012), deleted 2026-12-28; 0005 was renumbered to
0004 so the folder is sequential 0001–0004.

## Status

- Last completed: Phase 6 (add CAL-012, verify, commit, push)
- Next step: none — plan complete. All business rules docs added, CAL-003
  retired, CAL-012 added as Proposed.
- Open questions: none

## Phases

- [x] **Phase 1 — calendar.md:** add CAL-005…CAL-011 as Active,
      `Added: 2026-12-28`, exact text provided.
      Verify: all 7 rules appear under `## Current rules`, between CAL-003 and
      `## Retired rules`, correct format and text.
- [x] **Phase 2 — announcements.md:** add ANN-002…ANN-007 (Active) and
      ANN-008 (Proposed), `Added: 2026-12-28`.
      Verify: all 7 rules appear after ANN-001 and before `## Retired rules`;
      ANN-008 shows `Status: Proposed`.
- [x] **Phase 3 — README.md:** confirm index needs no change (both areas listed).
      Verify: index already lists Calendar and Announcements; no edit made.
- [x] **Phase 4 — verify, commit, push:** run build + tests (expect green),
      then commit and push to the feature branch.
      Verify: `dotnet build`, `dotnet test`,
      `dotnet format --verify-no-changes` all pass; `git push` succeeds.
- [x] **Phase 5 — retire CAL-003.** The calendar will be locked to bot-only
      changes: direct edits in Google cause permission problems, in particular
      the owner having to confirm every deleted event, and owner ownership
      keeps Google permission handling simpler. Move CAL-003 to
      `## Retired rules` with `Status: Retired`, `Retired: 2026-12-28`,
      `Reason:` and a `Note:` recording that the owner will investigate
      whether the premise holds and re-activate the rule if it does not.
      Verify: CAL-003 under `## Retired rules` with correct fields; all other
      rules untouched; `dotnet build`, `dotnet test`,
      `dotnet format --verify-no-changes` all pass; commit and
      `git push` succeed.
- [x] **Phase 6 — add CAL-012 (bot-only changes).** Calendar events can only
      be created, changed and deleted through the bot — Proposed,
      `Added: 2026-12-28`, confirmed by the owner after the CAL-003
      retirement. Add it after CAL-011, before `## Retired rules`.
      Verify: present with correct fields; all other rules untouched;
      `dotnet build`, `dotnet test`,
      `dotnet format --verify-no-changes` all pass; `git push` succeeds.
