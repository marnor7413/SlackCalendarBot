# Plan: update business rules docs

Branch: `feat/update-business-rules-docs`

Add confirmed business rules to the docs. Documentation only — no code, no
other changes. All dates use 2026-12-28.

## Status

- Last completed: Phase 4 (verify, commit, push)
- Next step: none — plan complete. All business rules docs added.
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
      Verify: `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`
      all pass; `git push` succeeds.
