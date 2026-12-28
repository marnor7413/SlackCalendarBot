# 0004 — README update and evaluation journal

Branch: `chore/vertical-slices` (PR #8) · Base: `origin/develop` @ `169044d` · Started: 2026-12-28

## Goal

Docs only, added on the PR #8 branch — no code changes. Update `README.md` per the requirement list, and create `docs/evaluation.md` with the user-supplied verbatim content (no agent-authored assessments). No IP addresses, host names, user names, email addresses or calendar ids in either file.

## Phases

- [x] **Phase 1 — Verify README claims against code.** Cross-check the README's config keys, required flags, defaults, endpoints, JSON shapes and OAuth scopes against the repo (`CalendarOptions`, `ValidateOnStart`, `McpCalendarClient`, endpoints, `Program.cs`), confirm that no authentication is registered anywhere, and confirm the `list_events` default page size (100) from Google's MCP tool reference. Verification: all remaining claims confirmed accurate in code; one finding resolved — the bot sends no `pageSize`/`pageToken` and ignores `nextPageToken`, so `GET /events` returns the first page only (at most 100 events).
- [x] **Phase 2 — Update `README.md`.** Add "Why this project exists" after the introduction (housing association, agentic-coding evaluation goal, setup: OpenCode in a Proxmox VM, Ollama on an RTX 5090 (32 GB), `qwen3.8:27b` with 64000 tokens, link to `docs/evaluation.md`); add the missing required `Calendar:CalendarId` to both configuration examples; state the first-100-events behaviour explicitly; extend the sign-in text (browser needed, token directory copied into containers, protect it like a password); add an Authentication subsection (no auth, trusted-network warning); link `AGENTS.md` and `docs/business-rules/README.md`. Leave all other content unchanged. Verification: diff review shows only the required changes and nothing else modified; grep finds no IPs, emails or private addresses; both examples contain all four required keys.
- [x] **Phase 3 — Create `docs/evaluation.md`.** Exactly the user-supplied text: the six questions, the four pre-filled Actions rows (empty "Did it help?" column), the empty Observations / Model comparison / Instructions reflected tables, and the six empty Conclusions headings. No agent-authored content. Verification: line-by-line comparison against the user's spec — 62/62 lines identical, nothing added or removed.
- [x] **Phase 4 — Gates, commit, push.** Verification: `dotnet build --no-restore` with 0 warnings; `dotnet test --no-build` 35/35 pass; `dotnet format --verify-no-changes` clean; a `docs:` commit with a subject of at most 50 characters pushed to `chore/vertical-slices`, advancing PR #8.

## Status

- Last completed: **Phase 4 — complete.** `README.md` updated and `docs/evaluation.md` created with the user-supplied content; the docs commit is pushed to `chore/vertical-slices`, advancing PR #8.
- Discrepancies found: both configuration examples omitted the required `Calendar:CalendarId` (the user-secrets example also omitted `Calendar:McpEndpoint`); the old README said sign-in is triggered by the first `GET /calendars`, while any authorized call to either endpoint can trigger it. Both fixed in the updated README.
- Definition of done: build 0 warnings, 35/35 tests, `dotnet format --verify-no-changes` clean, docs-only diff, no private identifiers in either file.
- Next step: hand over the README diff, the full `docs/evaluation.md` and the mismatch list to the user for review.
- Open questions: none
