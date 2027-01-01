# Plan: Slack conversation — part two

Continuation of plan 0009 (`0009-slack-conversation.md`), closed at
5.5.2. What 0009 built: members ask the bot about upcoming events
(CAL-005) in the appointed channel (on mention) or in a DM; the answer
is composed by the LLM in the member's language, with all event data and
date/time math from the calendar (LLM-001, LLM-007, LLM-010); the
answer is idempotent (SLK-004); a slow answer gets a 3-second notice
first, replaced by the answer (SLK-009); Slack receives blocks with an
escaped `text` per message (5.5.1, 5.5.2), and long answers (SLK-012)
and no whole-channel notification (SLK-013) are applied in code.

What remains in this plan:

- 5.5.3: the answer send sequence — direct, notice replacement, partial
  failure — owned by `HandleSlackMessage`.
- 5.5.4: reminders as plain section blocks.
- 6: wiring, docs, final check.

Owner decisions (2027-01-01):
- Phases keep the 5.5-series numbering from plan 0009.
- The branch for this plan is `feat/slack-conversation-part-two`,
  created from `origin/develop` after `feat/slack-conversation`
  (plan 0009) is merged.
- The approved one-argument
  `HandleSlackMessageResponse(bool ShouldReply)` record, backed up from
  the 0009 branch at the plan split, is re-applied as the first act of
  5.5.3 and committed together with the use-case rewrite.
- No new NuGet packages; owner handles secrets outside the repository.

## Phases

- [ ] 5.5.3 Answer send sequence: direct, notice replacement, partial failure (Application)
    - Goal: `HandleSlackMessage` formats the answer once (5.5.1) and owns
      the whole send sequence. A direct answer: part 1 is posted and the
      rest follow in the same thread (channel) or the same DM (a direct DM
      answer takes no thread note today — unchanged). The slow path
      (SLK-009): part 1 replaces the notice, with the same blocks and text
      as a direct answer, and the remaining parts follow in order in the
      same thread or DM. One failure rule everywhere: a definite failure of
      the first part (the notice replacement) falls back to posting it as a
      new message, then continues (today's behavior, extended); a failure
      on any later part logs a warning, stops, and never re-sends parts
      already sent (SLK-004); an unknown-outcome update is logged and not
      re-sent (ANN-010). The inbound handlers send nothing;
      `ShouldReply` only gates their log line.
    - Affected files:
      `src/SlackCalendarBot.Application/Features/HandleSlackMessage/HandleSlackMessage.cs`;
      `src/SlackCalendarBot.Application/Features/HandleSlackMessage/HandleSlackMessageResponse.cs`;
      `src/SlackCalendarBot.Infrastructure/Slack/SlackMessageHandler.cs`;
      `src/SlackCalendarBot.Infrastructure/Slack/SlackMentionHandler.cs`;
      `tests/SlackCalendarBot.Application.Tests/Features/HandleSlackMessage/HandleSlackMessageTests.cs`.
    - Verification: a 12,001-char direct answer makes two sends carrying
      the whole answer; a long answer replacing the notice arrives in
      order in a thread and in a DM, with the thread note once, last; a
      failure in the second part sends part 1 exactly once, resends
      nothing, logs a warning; "Fika & <!channel>" is clean in a direct
      answer and in a notice replacement; tests cite ANN-010, SLK-009,
      SLK-010, SLK-012 and SLK-013; gate green.

- [ ] 5.5.4 Reminders as plain section blocks (Application)
    - Goal: `SendAnnouncements` formats the final reminder text (LLM or
      template — never shortened) with `BuildReminder` into part(s) and
      sends them; ANN-010 handling is unchanged.
    - Affected files:
      `src/SlackCalendarBot.Application/Features/AnnounceUpcomingEvents/SendAnnouncements.cs`;
      `tests/SlackCalendarBot.Application.Tests/Features/AnnounceUpcomingEvents/SendAnnouncementsTests.cs`.
    - Verification: "Fika & <!channel>" → mention stripped and `&`
      escaped in `Text`; one event with a very long description → several
      section segments holding the complete content; many events stay
      complete; long `&`-heavy text stays within 4,000 after escaping;
      tests cite ANN-010 and SLK-013; gate green.

- [ ] 6. Wiring, docs, final check
    - Goal: DI registration in Host, a `README.md` note about the new
      conversation capability, final full gate.
    - Affected files: `src/SlackCalendarBot.Host/`; `README.md`.
    - Verification: full gate green; this plan has all boxes ticked and a
      closed Status section.

Out of scope (confirmed with plan 0009): event creation/change
(CAL-012…018), the admin role, new NuGet packages.

## Status

- Created 2027-01-01 as the continuation of plan 0009 (closed
  2027-01-01, completed through 5.5.2, `b6da38d`; branch
  `feat/slack-conversation` at `8ed086c`).
- 5.5.3 approved 2027-01-01, not started. First act: re-apply the
  backed-up `HandleSlackMessageResponse` record (see Owner decisions).
- 5.5.3 in progress (`3e5d17e`): direct and slow answers go through
  `BuildAnswer`; a direct answer over the limit is already split into
  its parts and sent in order (covered); a slow answer over the limit
  now replaces the notice with part 1, the rest following in the
  notice's thread with the note once, last; a definite update failure
  sends every part once, in order; an unknown outcome resends nothing.
  Verified: 4 new long-answer slow-path tests plus the existing slow-
  path and direct tests, full gate green. Not done yet in 5.5.3 (owner
  deferred to a later task): a failure on a later part logs a warning,
  stops, and never re-sends parts already sent.
- Open questions: none.
