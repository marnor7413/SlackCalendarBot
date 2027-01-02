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

- [ ] 5.5.3b Extract the answer sender into SendSlackAnswer (Application)
    - Goal: behavior-preserving extraction. `HandleSlackMessageUseCase`
      keeps deciding and composing; a new `public sealed class
      SendSlackAnswer` in the same slice owns everything sent to Slack:
      the direct answer, the slow-path notice and its replacement, and
      the answer-failure notice. Concrete class, no interface, shaped
      after `SendAnnouncements`. Log templates, member-facing texts and
      response values stay byte-identical; no new NuGet packages.
    - Moves to `SendSlackAnswer`: `ReplaceNoticeWithAnswerAsync(request,
      answerTask, ct)` (slow path: posts the notice, replaces it when the
      answer arrives), `SendAnswerAsync(request, answer, ct)` (part 1
      plus the remaining parts), `SendRemainingPartsAsync`,
      `SendAnswerFailureNoticeAsync`, the static
      `BuildAnswerText(isPrivateMessage, answer)` (appends the thread
      note for channel messages), the static `ToPart`, and the constants
      `ThreadNoteText`, `SlowAnswerNoticeText` and
      `AnswerFailureNoticeText`.
    - Stays in `HandleSlackMessageUseCase`: the SLK-001/002/004/005
      gates, `MarkAsProcessed`, the blank-message branch (SLK-008,
      `NotUnderstoodReply.Swedish`), `ComposeAnswerAsync` (including the
      empty-answer suppression and the `CalendarUnavailableText` path),
      `AnswerNotReadyAfterWindowAsync` and `ExpiredWindowAsync`,
      `TodayInCalendarZone`, the constants `CalendarUnavailableText` and
      `SlowAnswerWindow`, and the SLK-014 handling: the `try/catch`
      around the send, the "Could not send the answer" LogWarning and
      the `HandlerMustNotSend` response (the catch calls the now
      external `SendAnswerFailureNoticeAsync`).
    - Constructor dependencies after the change:
      `HandleSlackMessageUseCase` = IMessageIdempotencyService,
      ISlackConfiguration, ICalendarConfiguration, ICalendarClient,
      IConversationAnswerComposer, TimeProvider,
      ILogger<HandleSlackMessageUseCase>, SendSlackAnswer (drops
      ISlackClient — all its uses live in the moved methods);
      `SendSlackAnswer` = ISlackClient, ILogger<SendSlackAnswer> (does
      not need TimeProvider).
    - DI: `services.AddSingleton<SendSlackAnswer>();` next to the
      existing `AddSingleton<HandleSlackMessageUseCase>()` in
      `src/SlackCalendarBot.Infrastructure/Extensions/SlackInfrastructureExtensions.cs`.
    - Tests: the non-generic `Fakes` in the test file must also create
      `ILogger<SendSlackAnswer>` (NSubstitute) and `SendSlackAnswer`, and
      pass the sender into the use-case constructor; log assertions for
      the moved set retarget to `ILogger<SendSlackAnswer>` (template,
      arguments and level unchanged — only the category type changes).
      Then the single file splits: `HandleSlackMessageTests` keeps 17
      tests (the SLK-001/002/004/005 gates, `CalendarIsStillFetched`,
      `UsesCalendarsCurrentDateAsToday`,
      `AppliesCalendarZoneNotServerZone_Slk003`,
      `BlankMessage_DoesNotReadCalendar_Slk006`,
      `BlankMessage_DoesNotComposeAnswer`,
      `CalendarFailsAfterNotice_ResponseIsStillFalse`,
      `EmptyAnswer_ReplyIsSuppressed`,
      `EmptyAnswer_MarkedProcessedBeforeBlankCheck`,
      `CalendarUnavailable_MessageInThread`,
      `CalendarUnavailable_ResponseIsFalse`,
      `CalendarUnavailable_ResponseText_MatchesProductRule`,
      `CalendarUnavailable_ResponseIsSuppressed`,
      `CalendarFailsBeforeComposer_LogErrorNotException`);
      `SendSlackAnswerTests` gets 21 tests
      (`AnswersInThreadWithThreadNote`,
      `SendsNoticeBeforeAnswer_IsVisibleInThread`,
      `AnswerFails_NoticeIsNotReplaced_ErrorIsReported`,
      `AnswerFails_NoticeIsNotReplaced_ErrorIsReported_NoDuplicateNotice`,
      `AnswerCompletesAfterWindow_NoticeIsReplaced`,
      `AnswerFailsAfterNotice_ResponseIsStillFalse`,
      `AnswerContainsOnlySlashes_SendsOnlyOneMessage`,
      `AnswerContainsManySlashes_SendsOnlyThreeMessages`,
      `AnswerDoesNotExceedSlackLimit`,
      `SlowNotice_SentInThread`,
      `SlowNotice_SameTextAsComposer_Slk007`,
      `SlowNotice_UsesComposerAnswer_NotItsOwnText_Slk007`,
      `SlowAnswerWindow_NotDelayedByServerClock`,
      `SlowAnswerWindow_UsesCalendarTimezone_Slk003`,
      `SlowAnswerWindow_SameDurationAcrossZones`,
      `SlowWindow_NotExceededByLlmDelay`,
      `SlowWindow_NotExceededByCalendarDelay`,
      `SlowWindow_NotExceededByBothDelays`,
      `SlowWindow_CalendarDelayOnly_NotReplaced`,
      `SlowWindow_CalendarDelayOnly_NoticedOnlyOnce`,
      `SlowWindow_ComposerDelayOnly_Replaced`). Total 38 — all `[Fact]`,
      so methods = cases. In a later step the moved tests rename from
      `Execute_…` to `SendAnswer_…`.
    - Steps (each: build, full test run,
      `dotnet format --verify-no-changes`, own commit pushed to
      `feat/slack-conversation-part-two`, then stop and await
      approval):
      1. Record this phase (docs only) —
         `docs: add SendSlackAnswer phase to plan 0010`.
      2. Create `SendSlackAnswer`, move the members and constants, change
         the use-case constructor, register `AddSingleton`, rewire `Fakes`
         and retarget the moved log assertions — all 38 tests stay green
         in the single file —
         `refactor: extract send logic into SendSlackAnswer`.
      3. Split the test file into `HandleSlackMessageTests` (17) and
         `SendSlackAnswerTests` (21) — both green, total 38 —
         `test: split HandleSlackMessage tests by class`.
      4. Rename the moved tests `Execute_…` → `SendAnswer_…` —
         `test: rename moved sender tests to SendAnswer`.
      5. Tick 5.5.3b and update the Status section —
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
- 5.5.3 completed and approved 2027-01-02. Direct and slow answers are sent in
  order, in one or several parts. No part is ever resent (SLK-004). If an answer
  or a part of it fails, or the outcome is unknown, the member gets one failure
  notice (SLK-014). Commits: `ee513bc`, `cffa661`, `aff9b15`, `3e5d17e`,
  `1cea12b`, `bb625ac`, `3fc18ec`, `a8d7559`. Verified: 397 tests passed
  locally, 9 database tests skipped locally and run in GitHub Actions.
- 5.5.3b recorded 2027-01-02: the answer-sender extraction, phase before
  5.5.4, split of the 38 tests into 17 + 21 and the rename of the moved
  tests (`Execute_…` → `SendAnswer_…`) in a separate step.
- Next: 5.5.3b step 2 (the extraction) awaits approval.
- Open questions: none.
