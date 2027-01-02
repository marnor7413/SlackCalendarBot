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

- [x] 5.5.3 Answer send sequence: direct, notice replacement, partial failure (Application)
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

- [x] 5.5.3b Extract the answer sender into SendSlackAnswer (Application)
    - Goal: behavior-preserving extraction. `HandleSlackMessageUseCase`
      keeps deciding (the SLK-001/002/004/005 gates and
      `MarkAsProcessed`) and composing; a new `public sealed class
      SendSlackAnswer` in the same slice owns everything after the answer
      task is created. One public method:
      `Task<HandleSlackMessageResponse> SendAnswerAsync(HandleSlackMessageRequest
      request, Task<string> answerTask, CancellationToken
      cancellationToken)`. Concrete class, no interface, shaped after
      `SendAnnouncements`. Log templates, member-facing texts and
      response values stay byte-identical; no new NuGet packages.
    - `SendSlackAnswer` owns (all private except that one public method):
      the 3-second window (`SlowAnswerWindow`) and the slow-answer notice
      (`SlowAnswerNoticeText`) and its replacement, all answer parts, the
      response text (thread note via `ThreadNoteText` and
      `BuildAnswerText`), the answer-failure notice
      (`AnswerFailureNoticeText`), the `ToPart` helper, the
      "Replying to message" log, and the `HandleSlackMessageResponse` it
      returns.
    - `HandleSlackMessageUseCase` keeps: `ComposeAnswerAsync` (including
      the `CalendarUnavailableText` path), `TodayInCalendarZone`, and the
      `CalendarUnavailableText` constant; the blank-message branch
      (SLK-008, `NotUnderstoodReply.Swedish`) is passed to the sender as
      `Task.FromResult`.
    - Constructor dependencies after the change:
      `HandleSlackMessageUseCase` = IMessageIdempotencyService,
      ISlackConfiguration, ICalendarConfiguration, ICalendarClient,
      IConversationAnswerComposer, TimeProvider,
      ILogger<HandleSlackMessageUseCase>, SendSlackAnswer (drops
      ISlackClient — all its uses live in the moved methods);
      `SendSlackAnswer` = ISlackClient, TimeProvider,
      ILogger<SendSlackAnswer> (the 3-second window needs the injected
      clock).
    - DI: `services.AddSingleton<SendSlackAnswer>();` next to the
      existing `AddSingleton<HandleSlackMessageUseCase>()` in
      `src/SlackCalendarBot.Infrastructure/Extensions/SlackInfrastructureExtensions.cs`.
    - Tests: the non-generic `Fakes` in the test file must also create
      `ILogger<SendSlackAnswer>` (NSubstitute) and `SendSlackAnswer`, and
      pass the sender into the use-case constructor; log assertions for
      the moved set retarget to `ILogger<SendSlackAnswer>` (template,
      arguments and level unchanged — only the category type changes).
      Then the single file splits: a test method moves to
      `SendSlackAnswerTests` when its name contains `SlowAnswer`,
      `FastAnswer` or `AnswerOverSlackLimit`; the one exception is
      `Execute_SlowAnswer_CalendarFailsAfterNotice_...`, which stays in
      `HandleSlackMessageTests`. That is 21 methods and 21 cases moved,
      14 methods and 17 cases kept, 38 cases in total. In a later step
      the moved tests rename from `Execute_…` to `SendAnswer_…`.
    - Steps (each: build, full test run,
      `dotnet format --verify-no-changes`, own commit pushed to
      `feat/slack-conversation-part-two`, then stop and await
      approval):
      - [x] Step 1: Record this phase (docs only) —
         `docs: add SendSlackAnswer phase to plan 0010`.
         (commit `d8a0c60`, corrected in `d5c6f96`)
      - [x] Step 2: Create `SendSlackAnswer`, move the members and
         constants, change the use-case constructor, register
         `AddSingleton`, rewire `Fakes` and retarget the moved log
         assertions — all 38 tests stay green in the single file —
         `refactor: extract send logic into SendSlackAnswer`.
         (commit `1fe1797`)
      - [x] Step 3: Split the test file into
         `HandleSlackMessageTests` (14 methods, 17 cases) and
         `SendSlackAnswerTests` (21 methods, 21 cases) —
         both green, 38 cases in total —
         `test: split HandleSlackMessage tests by class`.
         (commit `4e4e361`)
      - [x] Step 4: Rename the moved tests `Execute_…` → `SendAnswer_…` —
         `test: rename moved sender tests to SendAnswer`.
         (commit `1ebce2f`)
      - [x] Step 5: Tick 5.5.3b and update the Status section —
         `docs: close 5.5.3b answer-sender refactor`.
    - Slice test command (test runner is Microsoft.Testing.Platform, see
      `global.json`):
      `dotnet test --no-restore --no-build --test-modules tests/SlackCalendarBot.Application.Tests/bin/Debug/net10.0/SlackCalendarBot.Application.Tests.dll --filter-class SlackCalendarBot.Application.Tests.Features.HandleSlackMessage.HandleSlackMessageTests`
      (…`SendSlackAnswerTests` after the split).
    - Affected files:
      `src/SlackCalendarBot.Application/Features/HandleSlackMessage/HandleSlackMessage.cs`;
      `src/SlackCalendarBot.Application/Features/HandleSlackMessage/SendSlackAnswer.cs` (new);
      `src/SlackCalendarBot.Infrastructure/Extensions/SlackInfrastructureExtensions.cs`;
      `tests/SlackCalendarBot.Application.Tests/Features/HandleSlackMessage/HandleSlackMessageTests.cs`;
      `tests/SlackCalendarBot.Application.Tests/Features/HandleSlackMessage/SendSlackAnswerTests.cs` (new).
    - Verification: build, tests and formatting green after every step;
      all 38 tests pass in the two files with unchanged log templates,
      member-facing texts, log levels and response values; no new
      dependencies.

- [x] 5.5.3c Bug fix: tell the member when the slow answer also fails (Application)
    - Goal: in `ReplaceNoticeWithAnswerAsync`, when the slow-answer notice
      could not be sent, the answer is sent as a new message — and if
      that send fails too, the exception escaped to the handler and the
      member was never told (SLK-014). Both the fast path and this path
      now share one method that sends the answer or, on failure, logs the
      failure once as a warning with the message id, sends the one
      failure notice in the same conversation, never re-sends the answer,
      and returns `ShouldReply: false, HandlerMustNotSend: true`; no
      exception escapes, not even if the failure notice also fails
      (SLK-014, LOG-001, ANN-010).
    - Affected files:
      `src/SlackCalendarBot.Application/Features/HandleSlackMessage/SendSlackAnswer.cs`;
      `tests/SlackCalendarBot.Application.Tests/Features/HandleSlackMessage/SendSlackAnswerTests.cs`.
    - Verification: two new tests (notice + answer fail, failure notice
      succeeds; all three sends fail) failed with
      `SlackSendFailedException` escaping through
      `ReplaceNoticeWithAnswerAsync` before the fix, and pass after;
      399 tests pass locally, 9 database tests skipped locally and run in
      GitHub Actions; `dotnet format --verify-no-changes` green.
      Commit: `0afea41`.

- [x] 5.5.4 Reminders as plain section blocks (Application)
    - Goal: `SendAnnouncements` formats the final reminder text (LLM or
      template — never shortened) with `BuildReminder` into part(s) and
      sends them; ANN-010 handling is unchanged.
    - Affected files:
      `src/SlackCalendarBot.Application/Features/AnnounceUpcomingEvents/SendAnnouncements.cs`;
      `tests/SlackCalendarBot.Application.Tests/Features/AnnounceUpcomingEvents/SendAnnouncementsTests.cs`.
    - Verification: "Fika & <!channel>" → mention stripped and `&`
      escaped in `Text`; one event with a very long description → several
      section segments holding the complete content; long `&`-heavy text
      stays within 4,000 after escaping; tests cite ANN-010 and SLK-013;
      gate green.

- [x] 5.5.5 Handlers send nothing; the response keeps only ShouldReply (Application, Infrastructure)
    - Goal: finish what 5.5.3 left out: the inbound handlers send nothing, and
      `HandleSlackMessageResponse` is the approved one-argument
      `HandleSlackMessageResponse(bool ShouldReply)` record (owner decision of
      2027-01-01; 5.5.3 goal: "The inbound handlers send nothing; `ShouldReply`
      only gates their log line"). `SendSlackAnswer` always puts the answer or
      the one failure notice into Slack itself, so the handlers' send branch
      could never run today (SLK-004). Remove it, together with the dead `Text`,
      `ReplyInThread` and `HandlerMustNotSend` properties, `BuildAnswerText` and
      the then-unused `ThreadNoteText` constant in `SendSlackAnswer`; the
      handlers keep only the `ShouldReply`-gated log line.
    - Refactoring: what the bot sends to Slack and the values of `ShouldReply`
      stay the same. Assertions on the removed properties may be removed, but
      every test must still check what was sent to Slack, or that nothing was
      sent.
    - Affected files:
      `src/SlackCalendarBot.Application/Features/HandleSlackMessage/HandleSlackMessageResponse.cs`;
      `src/SlackCalendarBot.Application/Features/HandleSlackMessage/SendSlackAnswer.cs`;
      `src/SlackCalendarBot.Infrastructure/Slack/SlackMessageHandler.cs`;
      `src/SlackCalendarBot.Infrastructure/Slack/SlackMentionHandler.cs`;
      `tests/SlackCalendarBot.Application.Tests/Features/HandleSlackMessage/HandleSlackMessageTests.cs`;
      `tests/SlackCalendarBot.Application.Tests/Features/HandleSlackMessage/SendSlackAnswerTests.cs`.
    - Verification: build, tests and formatting green; every test in the two
      files still asserts what was sent to Slack, or that nothing was sent;
      the handlers no longer reference `ISlackClient`.

- [x] 6. Wiring, docs, final check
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
- 5.5.3 completed and approved 2027-01-02. Direct and slow answers are sent in
  order, in one or several parts. No part is ever resent (SLK-004). If an answer
  or a part of it fails, or the outcome is unknown, the member gets one failure
  notice (SLK-014). Commits: `ee513bc`, `cffa661`, `aff9b15`, `3e5d17e`,
  `1cea12b`, `bb625ac`, `3fc18ec`, `a8d7559`. Verified: 397 tests passed
  locally, 9 database tests skipped locally and run in GitHub Actions.
- 5.5.3b completed 2027-01-02: the answer-sender extraction, phase before
  5.5.4. `SendSlackAnswer` owns everything after the answer task is
  created (the 3-second window, the notice and its replacement, all
  parts, the failure notice, the "Replying to message" log and the
  response) behind one public `SendAnswerAsync(request, answerTask,
  cancellationToken)`; the use case keeps the gates, `MarkAsProcessed`,
  the blank reply (as `Task.FromResult`), `ComposeAnswerAsync`,
  `TodayInCalendarZone` and `CalendarUnavailableText`. The 38 tests split
  into 21 moved (methods with `SlowAnswer`/`FastAnswer`/
  `AnswerOverSlackLimit`, except
  `Execute_SlowAnswer_CalendarFailsAfterNotice_...`) and 14 kept methods
  (17 cases); the moved tests were renamed `Execute_…` → `SendAnswer_…`.
  Commits: `1fe1797` (extraction), `4e4e361` (split), `1ebce2f` (rename)
  and this docs commit. Verified: 397 tests passed locally, 9 database
  tests skipped locally and run in GitHub Actions.
- 5.5.3c completed and approved 2027-01-02: when the slow-answer notice
  could not be sent, a failing answer send no longer escapes to the
  handler. Both the fast path and the notice-failed path now share one
  method that sends the answer or the one failure notice in the same
  conversation, never re-sends the answer and never throws (SLK-014,
  ANN-010, LOG-001). Commits: `0afea41` (tests and fix) and this docs
  commit. Verified: 399 tests passed locally, 9 database tests skipped
  locally and run in GitHub Actions; `dotnet format --verify-no-changes`
  green.
- 5.5.4 completed and approved 2027-01-02: reminders are sent as plain
  section blocks. `SendAnnouncements` formats the final reminder text (LLM or
  template, never shortened) with `SlackMessageFormatter.BuildReminder` into
  part(s) and sends them; the mention is stripped and `&` escaped in `Text`
  (ANN-010, SLK-012, SLK-013). Commits: `ee8c03e` and `33bca06` (plan wording)
  and this docs commit. Verified: 411 tests total, 402 passed locally, 9
  database tests skipped locally and run in GitHub Actions; `dotnet format
  --verify-no-changes` green.
- 5.5.5 completed and approved 2027-01-02: the inbound handlers no longer send
  anything, and `HandleSlackMessageResponse` is the approved one-argument
  `HandleSlackMessageResponse(bool ShouldReply)` record. The dead send branch in
  the handlers, the unused `Text`, `ReplyInThread` and `HandlerMustNotSend`
  properties, `BuildAnswerText` and the then-unused `ThreadNoteText` constant in
  `SendSlackAnswer` are removed; the handlers keep only the `ShouldReply`-gated
  log line and no longer reference `ISlackClient`. What the bot sends to Slack
  and the `ShouldReply` values are unchanged (SLK-004). Commit: `d311a49` (work)
  and this docs commit (approval). Verified: build, tests and formatting green.
- 6 completed and approved 2027-01-02: the Host DI for the Slack conversation was
  checked and is already in place — `AddSlackInfrastructure` registers
  `SendSlackAnswer` and `HandleSlackMessageUseCase`, and `AddSlackNet` registers
  the two handlers — so it is unchanged. The README gains a member-facing section
  (what members can do in Slack, and what they see when an answer is slow, long,
  or fails) and the context is corrected to 96000 tokens. Commit: `5a67dcf`
  (README) and this docs commit (phase tick). Verified: build 0 warnings, 402
  tests passed, 9 database tests skipped locally and run in GitHub Actions,
  `dotnet format --verify-no-changes` clean.
- Closed 2027-01-02: all phases complete (5.5.3, 5.5.3b, 5.5.3c, 5.5.4, 5.5.5, 6);
  all boxes ticked and this Status section closed. Branch
  `feat/slack-conversation-part-two`.
- Open questions: none.
