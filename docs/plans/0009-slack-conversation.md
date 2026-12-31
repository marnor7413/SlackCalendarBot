# Plan: Ask about upcoming events in Slack

Members can ask the bot about upcoming events (CAL-005): "what's coming up"
list questions and point questions about one specific event (e.g. "How many
days until the AGM?"). The bot answers in the appointed channel only on
mention, in a thread (SLK-001…003), in the member's language (LLM-001),
short and plain (LLM-010), with all event data and date/time math from the
calendar and code (LLM-007), an idempotent answer (SLK-004), a
not-understood reply with a capability example (SLK-008), a purpose-keeping
reply out of purpose (LLM-009), and a thread note on how to continue (SLK-010).

Owner decisions (2026-12-30):
- Slice = only "members ask about upcoming events" (a); event creation and
  change (CAL-012…018) and the admin role stay out of scope.
- Question answers = lists **and** point questions about one specific
  upcoming event.
- "Upcoming" = today through 30 days, the existing
  `CalendarOptions.DefaultDaysAhead = 30`.
- SLK-009 is implemented in this slice: if the answer takes more than 3
  seconds, the bot posts a short note in the member's language
  (e.g. "Ett ögonblick, jag kollar...") in the thread and replaces it with
  the answer.
- Plumbing: the three pinned `Microsoft.Extensions.Configuration.*`
  packages move from 11.0.1 to 10.0.16 in this branch, so the stack is
  back aligned.
- Branch `feat/slack-conversation` from `origin/develop` (`9e9271d`).
- No new NuGet packages; owner handles secrets outside the repository.

## Phases

- [x] 1. Align the three Configuration packages
    - Goal: `Directory.Packages.props` pins
      `Microsoft.Extensions.Configuration.EnvironmentVariables`, `.Json`
      and `.UserSecrets` at 10.0.16, matching the rest of the stack.
    - Affected files: `Directory.Packages.props`.
    - Verification: one restore, then build + tests +
      `dotnet format --verify-no-changes` pass, and
      `dotnet list package` shows all three at 10.0.16.

- [x] 2. Slack client: update an already-sent message
    - Goal: `ISlackClient` and the infrastructure `SlackClient` gain
      `UpdateMessageAsync(channelId, ts, text)` with the same
      definite-failure / unknown-outcome distinction as
      `SendMessageAsync` (ANN-010). Needed by SLK-009.
    - Affected files:
      `src/SlackCalendarBot.Application/Abstractions/ISlackClient.cs`;
      `src/SlackCalendarBot.Infrastructure/Slack/SlackClient.cs` (and
      registration/clients around it as needed).
    - Verification: tests for the new method + gate.

- [x] 3. Conversation answer composer (language and text)
    - Goal: a new Application feature and an Infrastructure LLM
      implementation, modeled on `AnnounceUpcomingEvents`: takes the
      structured event facts (calendar data only, LLM-007) plus the
      member's message, and returns a short, plain answer (LLM-010) in the
      member's language — Swedish in → Swedish out, otherwise English,
      decided from the current message only, never remembered (LLM-001).
      LLM-009: out-of-purpose requests get a purpose-keeping reply that
      states the bot's capabilities, in the member's language. Always a
      Swedish/English template fallback when the LLM fails or is
      unavailable.
    - Affected files: a new
      `src/SlackCalendarBot.Application/Features/` slice for the composer
      (use case + interfaces + models);
      `src/SlackCalendarBot.Infrastructure/Llm/` implementation;
      matching tests.
    - Verification: composer tests citing LLM-001, LLM-007, LLM-009 and
      LLM-010 + gate.

- [ ] 4. Answer members in `HandleSlackMessage`
    - Goal: replace the "inte riktigt klar än" placeholder with a real
      answer. Mention in the appointed channel or DM → classify the
      question (upcoming-events list, point question about one event, or
      not understood / out of purpose) → build the answer in code from
      `ListUpcomingEvents` (today → 30 days) — for point questions the LLM
      only names which event the member means and all relative date/time
      math stays in code (LLM-007) → SLK-010 thread note on thread answers
      → SLK-008 not-understood reply with a capability and an example →
      LLM-009 purpose-keeping reply. Idempotency (SLK-004) and the
      plain-language failure message (SLK-007) stay in place.
    - Affected files:
      `src/SlackCalendarBot.Application/Features/HandleSlackMessage/`;
      infrastructure handler wiring as needed;
      `tests/.../HandleSlackMessage/` tests.
    - Verification: tests citing CAL-005, SLK-004, SLK-007, SLK-008,
      SLK-010, LLM-001 and LLM-009 + gate.

- [ ] 5. SLK-009: 3-second notice and replacement
    - Goal: while an answer is in progress, if it is still not ready after
      3 seconds the bot posts "Ett ögonblick, jag kollar..." (member's
      language) in the thread and replaces it with the answer when it is
      ready. A fast answer is sent once, as it is today.
    - Affected files: the conversation handling from phase 4; the
      `UpdateMessageAsync` support from phase 2.
    - Verification: tests with controlled delays covering both the fast
      and the slow path, citing SLK-009 + gate.

- [ ] 6. Wiring, docs, final check
    - Goal: DI registration in Host, a `README.md` note about the new
      conversation capability, final full gate.
    - Affected files: `src/SlackCalendarBot.Host/`; `README.md`.
    - Verification: full gate green; this plan has all boxes ticked and a
      closed Status section.

Out of scope (confirmed): event creation/change (CAL-012…018), the admin
role, new NuGet packages, new persisted data.

## Status

- Last completed: phase 3 (conversation answer composer, `90a6783`).
- Next step: wait for owner approval, then start phase 4 (answer members
  in `HandleSlackMessage`).
- Open questions: none — all scope questions answered by the owner on
  2026-12-30.
