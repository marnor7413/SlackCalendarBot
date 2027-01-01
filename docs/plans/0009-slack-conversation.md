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

Owner decisions (2026-12-31):
- Phase 4 scope extended, owner-approved: a log table in the database
  (only warnings and errors by default; the log level is owner-controlled
  and changeable without a restart), and the event name stored on every
  recorded sent reminder (ANN-014).
- New rules activated by the owner: SLK-011, ANN-014, LOG-001 and LOG-002
  (new Logging area file).

Owner decisions (2026-12-31, after live testing of phase 4):
- A creation request in Slack was answered with the event list, because
  the LLM instructions never say that creating, changing or deleting an
  event is not yet possible. Owner-approved fix: such requests get the
  fixed purpose-keeping reply (LLM-009) until the creation slice is
  built (new LLM-012, Proposed).
- The console was flooded with hundreds of log lines in ~5 minutes while
  the bot was idle: the sink's own "Dropped N log line(s)" line re-enters
  its own queue every time the worker drops a batch. Owner-approved fix:
  the sink's own diagnostic lines go to the console only and never
  re-enter the buffer (new LOG-003, Proposed).
- The log level must no longer live in the database. It moves to
  appsettings in a dedicated `LogSink` section (owner chose option A:
  dedicated section, console and store levels stay independent), default
  warning and errors, and the `Settings` table is dropped by a new
  migration (new LOG-004, Proposed, replacing the mechanism of LOG-002,
  which the owner can retire).

Owner decisions (2027-01-01, after live testing of phase 4.5):
- LLM-012 (fixed purpose-keeping reply for create/change/delete
  requests) is unnecessary — the creation slice is coming soon.
  Remove the rule from `llm.md` by hard delete (no Retired entry)
  together with the instruction line, the OUT_OF_PURPOSE trigger
  clause and the test. The general LLM-009 purpose-keeping reply
  stays. Until the creation slice exists, such requests simply
  get the normal event-based answer.
- The upcoming-events answer rendered as a proper list in Swedish but
  as a semicolon-separated one-liner in English. Both are
  LLM-written text (the send path keeps line breaks; the code
  template is Swedish only), and the instructions say nothing about
  layout, so the model was free to run it on one line. Approved fix:
  an instruction line listing the events one per line (new LLM-014,
  Proposed) — instruction over code guard, per the 4.5 precedent.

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

- [x] 4. Answer members in `HandleSlackMessage`
    - Scope extended 2026-12-31 by the owner: a log table in the database
      (LOG-001/002), the event name on recorded sent reminders (ANN-014),
      and the new business rules. Steps:
    - 4.1 Business rules: SLK-011 in `slack.md`, ANN-014 in
      `announcements.md`, LOG-001 and LOG-002 in a new `loggning.md` area
      file, README index row. All Active, owner-approved.
      Verification: rule format per `docs/business-rules/README.md`;
      README index row points to the new file.
    - 4.2 Event name on `SentReminder` (ANN-014): required `EventName` on
      the domain entity, EF configuration, repository, the reminder /
      `SentReminderDto` models carry it, and
      `SendAnnouncements.SaveAsPending` writes `CalendarEvent.Summary`.
      New migration; existing migrations untouched.
      Verification: a test proving the name is stored, citing ANN-014 +
      gate.
    - 4.3 Log table in the database (LOG-001/002): a new entity and table
      in the `scb` schema (when, level, category, message, optional
      details) + new migration. A log sink that writes only entries the
      log level allows (LOG-002, default: warning and error) and only for
      the bot's own `SlackCalendarBot.*` categories — never the
      SlackNet-internal logs, never member text (LOG-001). The log level
      is read from a small settings table in the database, so the owner
      can change it without a restart (LOG-002), falling back to warning
      when the row is missing or invalid.
      Verification: unit tests of the filter (our warning → stored, info
      → skipped, Slack-internal warning → skipped) and of the level
      fallback + gate.
    - 4.4 Rewrite the `HandleSlackMessage` use case, async: fetch today
      → 30 days via `ICalendarClient` + `ICalendarConfiguration`
      (CAL-005), compose the answer with `IConversationAnswerComposer`
      (LLM-001/009/011), DM → answer without thread note, channel →
      answer + SLK-010 thread note, blank message → not-understood reply
      (SLK-008), calendar cannot be read → SLK-011/SLK-007 Swedish reply
      + logged warning, never throws. Both Slack handlers await the use
      case.
      Verification: tests citing CAL-005, SLK-004, SLK-007, SLK-008,
      SLK-010, SLK-011, LLM-001, LLM-009 and LLM-011 + gate.
    - Close out: tick this checkbox, update `## Status`, report to
      the owner (branch, commits, verified, not verified), stop for the
      next phase.

Phases added 2026-12-31 from live testing of phase 4, owner-approved:

- [x] 4.5 Direct answers to event detail questions, and event lists one
      per line
    - First half, shipped then removed (owner decision 2027-01-01):
      the purpose-keeping reply for create/change/delete requests,
      shipped 2026-12-31 as `bdd850c` (instruction line + explicit
      OUT_OF_PURPOSE trigger + LLM-012 in `llm.md`). The creation
      slice is coming soon, so the owner removed LLM-012 by hard
      delete from `llm.md`, together with the instruction line, the
      trigger clause and the test. The general LLM-009
      purpose-keeping reply stays.
    - Second half, the direct answers, still in scope: a detail
      question such as "har någon av dem en beskrivning?" got the same
      bare event list; the owner asked for a freer, direct answer.
      Cause: `ConversationEventFacts` dropped
      `CalendarEvent.Description`, so the facts — the LLM's only
      material (LLM-007) — had no descriptions at all. Fix: carry the
      description in the facts and the two display paths (LLM material
      and the Swedish template fallback), add one instruction line
      telling the model to answer a detail question directly, naming
      the event, saying when it has no description; LLM-013 as
      Proposed in `llm.md` (owner activates). The validator stays
      unchanged: with events in the facts an answer must still name a
      real event, which the instruction now steers the model to do.
    - Third half, added 2027-01-01 from the live test: the upcoming-events
      answer was a proper list in Swedish but a semicolon one-liner in
      English — the model wrote both, and the instructions say nothing
      about layout. Fix: one instruction line listing the events one
      per line; LLM-014 as Proposed in `llm.md` (owner activates).
    - Affected files: `Instructions()`, `EventLine()` in
      `src/SlackCalendarBot.Infrastructure/Llm/LlmConversationAnswerComposer.cs`;
      `ConversationFacts.cs` (Description on the record + mapping in
      `Create`); `ConversationTemplateBuilder.cs` (`EventTail` carries the
      description); `LlmConversationAnswerComposerTests.cs`,
      `ConversationFactsTests.cs`, `ConversationTemplateBuilderTests.cs`;
      LLM-013 and LLM-014 in `docs/business-rules/llm.md`.
    - Verification: red then green for each rule — facts map the
      description (Application.Tests), the template lists it, and the
      LLM instructions carry the description, the direct-answer case and
      the one-event-per-line case (Infrastructure.Tests); gate green; the
      owner re-runs the live Slack DM for the description question and
      the upcoming-events list in Swedish and English.

- [x] 4.6 Break the log sink's self-loop
    - Goal: the sink's own "Dropped N log line(s) (LOG-002)" console line
      never re-enters the buffer, so the drop → relog → drop cycle (one
      EF SELECT per batch, hundreds of lines in ~5 minutes idle) stops.
      Sink diagnostics stay console only. LOG-003 as Proposed in
      `loggning.md` (owner activates).
    - Affected files: `LogLineFilter.cs`, `LogSinkProvider.cs`,
      `LogSinkWorker.cs` (comments/capture); `LogSinkProviderTests.cs`
      and `LogSinkWorkerTests.cs`; LOG-003 in
      `docs/business-rules/loggning.md`.
    - Verification: new test first, red then green (sink's own category
      is never captured); all existing logging tests pass; gate green;
      the owner confirms the idle bot stays quiet in Slack.

- [x] 4.7 Log level from appsettings, remove the Settings table
    - Goal: the minimum stored log level moves to a dedicated
      `LogSink:MinimumLevel` section in appsettings (owner chose the
      dedicated section: console and stored levels stay independent),
      default Warning, read once per worker run via typed options with
      monitor (editable in the file, no restart — keeps the LOG-002
      property), replacing the per-batch SELECT. The `Settings` table
      (single purpose: the log level) is removed: `Setting` entity,
      `SettingConfiguration`, the `DbSet`, plus a new migration dropping
      `scb.Settings`; the applied `AddLogEntriesAndSettings` migration
      stays untouched. LOG-004 as Proposed in `loggning.md`, replacing
      the mechanism of LOG-002, which the owner retires when ready.
    - Affected files: new `LogSinkOptions` option class;
      `LogSinkWorker.cs`, `LogLineFilter.cs`;
      `AnnouncementInfrastructureExtensions.cs` (registration);
      `Setting.cs`, `SettingConfiguration.cs`,
      `AnnouncementDbContext.cs`; new drop migration;
      `LogSinkWorkerTests.cs` rewritten options-based;
      `src/SlackCalendarBot.Host/appsettings.json`;
      `docs/business-rules/loggning.md`.
    - Verification: new test first, red then green (level set from
      appsettings is honored, no DB read); default-Warning and
      explicit-level facts pass locally and in CI; gate green; generated
      migration SQL reviewed before commit; the owner runs the migration
      and confirms the bot starts and stores at the chosen level.

- [x] 5. SLK-009: 3-second notice and replacement
    - Goal: while an answer is in progress, if it is still not ready after
      3 seconds the bot posts "Ett ögonblick, jag kollar..." (member's
      language) in the thread and replaces it with the answer when it is
      ready. A fast answer is sent once, as it is today.
    - Affected files: the conversation handling from phase 4; the
      `UpdateMessageAsync` support from phase 2.
    - Verification: tests with controlled delays covering both the fast
      and the slow path, citing SLK-009 + gate.

Phases added 2027-01-01 from the owner-approved phase 5.5 plan (SLK-012:
Long answers, SLK-013: Never notify the whole channel). The owner approved
the split points, the escape order (& first, exactly once), the grapheme-
safe trim boundary, and that no support for SLK-013's exception clause is
built yet. No visible content is ever shortened: no 3,000 visible limit and
no description limit for the LLM; only a message's `text` may be trimmed.

- [x] 5.5.1 Message model and pure formatter (Application)
    - Goal: send Slack blocks, not plain text, so an LLM answer renders as
      Markdown (events stay one per line, LLM-014) while reminders stay
      plain. A new `Messages` slice in Application with `SlackMessagePart`
      (its `Text`, for mobile notifications, plus block segments) and
      `SlackMessageSegment` (Markdown or PlainText, with display content).
      `SlackMessageFormatter` builds the parts and applies every
      cross-cutting rule in code: `BuildAnswer(answer, withThreadNote)` →
      one or more parts; `BuildReminder(text)` → one part. In both it
      strips whole-channel mentions from all content (SLK-013); for an
      answer it splits over 12,000 characters into parts at
      event/line boundaries (only a single line over 12,000 splits between
      words) and appends the SLK-010 thread note once, last, on the final
      answer part when there is one; for a reminder it splits over 3,000
      characters into section segments. Every part's `Text` is built from
      the visible content: `&` then `<` then `>` escaped exactly once,
      at most 4,000 characters after escaping, "..." only when trimmed,
      never cutting inside an escape or an emoji. Named constants name
      Slack's published limits (12,000 Markdown per message, 3,000 section
      text, 4,000 message text). Application references no SlackNet type.
    - Affected files: new `src/SlackCalendarBot.Application/Messages/`
      slice; new
      `tests/SlackCalendarBot.Application.Tests/Messages/SlackMessageFormatterTests.cs`.
    - Verification: a 12,000-char answer is one part and 12,001 is two,
      with the parts together holding the whole answer; a reminder at 3,000
      is one segment and 3,001 is two; "Fika & <!channel>" loses the
      mention and the `&` is escaped in `Text`; an all-`&` text stays
      ≤ 4,000 after escaping without splitting an escape; a trim boundary
      never splits an emoji; the SLK-010 note appears once, last, channel
      only; tests cite SLK-010, SLK-012 and SLK-013; gate green.

- [x] 5.5.2 Blocks-capable Slack client (Application contract + Infrastructure)
    - Goal: `ISlackClient.SendMessageAsync` and `UpdateMessageAsync` take a
      `SlackMessagePart` instead of a raw string, so replacing the notice
      and a direct answer look identical. `SlackClient` maps Markdown
      segments to MarkdownBlock and PlainText segments to SectionBlock with
      a plain `TextObject` (calendar data can then create no links or
      mentions), always sets `Text` (the part's escaped text, for mobile
      notifications), and keeps the ts return and the ANN-010 exception
      mapping. `chat.postMessage` and `chat.update` carry the same blocks
      and text.
    - Affected files:
      `src/SlackCalendarBot.Application/Abstractions/ISlackClient.cs`;
      `src/SlackCalendarBot.Infrastructure/Slack/SlackClient.cs`;
      `tests/SlackCalendarBot.Infrastructure.Tests/Slack/SlackClientTests.cs`.
    - Verification: `SlackClientTests` assert the exact request objects
      (blocks + text + channel/thread) for both send and update; gate
      green; no SlackNet type leaks into Application.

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
      re-sent (ANN-010). The inbound handlers only send the parts they are
      given.
    - Affected files:
      `src/SlackCalendarBot.Application/Features/HandleSlackMessage/HandleSlackMessage.cs`;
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

Out of scope (confirmed): event creation/change (CAL-012…018), the admin
role, new NuGet packages. ("No new persisted data" was lifted on
2026-12-31 by the owner: the log table and the event name on
SentReminders are in scope.)

## Status

- Last completed: 5.5.2 (blocks-capable Slack client): `b6da38d`, see
  the 5.5.2 entry below. Before that: 5.5.1 (message model and pure
  formatter in Application, SLK-010/012/013): `ab3ded4`, see the 5.5.1
  entry below. Before that: phase 5 (SLK-009, 3-second notice and
  replacement): see the phase 5 entry below. Before that: phase 4.7 (log level from
  appsettings): `7ae43d4` (level from the `LogSink` section), `56d4bc3`
  (settings table out of the model), `5e57b1e` (migration dropping
  `scb.Settings`), `9ec8591` (README and appsettings), `bbfe0f4`
  (LOG-004 Active, LOG-002 Retired, citations flipped). Before that:
  4.6 from `c2216ff` (close out `b831869`) and 4.5 (see the entries
  below).
- Phase 4.5: first attempt (`397c177`, one capability line) failed live;
  the owner chose "strengthen instruction" over a code guard. Rework
  `bdd850c` shipped the create/change/delete purpose-keeping reply,
  but the owner removed it on 2027-01-01 (the creation slice is
  coming): LLM-012 hard-deleted from `llm.md`, instruction line and
  OUT_OF_PURPOSE trigger clause gone; the general LLM-009 reply
  stays. The detail-question half is done: `Description` is now on
  the facts, the template and the LLM material, plus a direct-answer
  instruction (LLM-013, Active), commits `b749d22` onward; all new
  tests red-then-green; gate green. The one-liner event list (English
  one-liner vs Swedish bullets) got the one-event-per-line
  instruction line (LLM-014, Active, `ca8a129`). Owner confirmed the
  live retest (description question and the upcoming-events list in
  Swedish and English) 2027-01-01 — checkbox ticked, LLM-013 and
  LLM-014 activated.
- Phase 4.6: code done 2027-01-01 (commits from `97dc289` onward) —
  the sink never captures its own category
  (`LogLineFilter.IsSinkCategory`, provider gate, `ShouldStore`
  consistent); red-then-green
  (`LogSinkProviderTests.Log_SinkCategory_LogIsNotEnqueued`,
  `LogLineFilterTests` sink cases); LOG-003 added in `loggning.md`;
  gate green. Owner confirmed 2027-01-01: the idle bot's log output
  is calm, the "Dropped N" note appears once per real drop, and the
  description question plus the English upcoming-events list work —
  box ticked, LOG-003 activated. Next: phase 4.7 (LOG-004) on the
  owner's go-ahead.
- Phase 4.7: the minimum stored level now comes from the
  `LogSink:MinimumLevel` section (typed options with monitor, default
  Warning) instead of a per-batch SELECT; the `Settings` table is gone —
  `Setting` entity, configuration, `DbSet`, and the drop migration of
  `scb.Settings`, while the applied `AddLogEntriesAndSettings`
  migration stays untouched; `LogSinkWorkerTests` rewritten
  options-based, red-then-green; gate green on every commit. The owner
  ran the migration against the shared database and confirmed the bot
  starts and stores at the chosen level (2027-01-01). On the owner's
  explicit approval the statuses flipped: LOG-002 Retired
  (2027-01-01, replaced by LOG-004), LOG-004 Active — rule file and
  code/test citations in the same commit, `bbfe0f4`. Box ticked.
- Phase 5: SLK-009 slow-answer notice and replacement (2027-01-01).
  Three commits: `871585f` (log category gate moved into
  `CreateLogger`), `cb1d68d` (`SendMessageAsync` returns the sent
  message's ts; new `UpdateMessageAsync` with the ANN-010 semantics;
  `SlackSendFailedException` and the definite
  `SlackUpdateFailedException`), `47a22c9` (the use case: if the
  answer is not ready within 3 s it posts the fixed notice "Ett
  ögonblick, jag kollar..." — never threaded in a DM (SLK-010), in
  the question's thread in a channel (SLK-003) — and replaces it with
  the answer; a failed notice send falls back to the normal answer
  path; a definite replace failure resends the answer once, an unknown
  outcome is only logged (ANN-010); the handlers no longer send when
  the use case says `HandlerMustNotSend`; the deterministic
  `ExpiredWindowTimeProvider` fake drives the 3-second window).
  Owner's five cases: cases 1, 2, 3a, 3b and 5 are covered by the new
  tests; case 4's calendar half by the new DM/channel Theory test, and
  its LLM half was already covered by the existing LLM-011 composer
  contract ("a failed composition never throws"). Gate green (0
  warnings, 372 tests, 0 failed, format clean) before each commit.
  Notice language: the owner chose the fixed Swedish notice over
  SLK-009's "member's language" for this fixed notice — flag raised in
  the final report, rule files untouched. Box ticked. Owner confirmed
  live 2027-01-01: the "wait a minute" text appeared and was replaced
  with the answer.
- Phase 5.5 (Long answers, SLK-012; never notify the whole channel,
  SLK-013): approved 2027-01-01. Blocks instead of plain text, no visible
  shortening (only a message's `text` may be trimmed to 4,000). Four
  phases, 5.5.1–5.5.4, each ending in the gate, a ticked checkbox, commit
  and push.
- Phase 5.5.1: 2027-01-01, `ab3ded4`. New `Messages` slice in
  Application: `SlackMessagePart` (Text + segments),
  `SlackMessageSegment` (Markdown or PlainText) and the pure
  `SlackMessageFormatter` — `BuildAnswer` splits over 12,000 at
  event/line boundaries with the SLK-010 thread note once, last, visible
  in the final part's segment; `BuildReminder` splits over 3,000 into
  section segments; whole-channel mentions stripped everywhere (SLK-013);
  message `text` escaped exactly once (`&` then `<` then `>`), at most
  4,000, "..." only when trimmed, never splitting an escape or a
  grapheme (SLK-012). 14 new tests cite SLK-010/012/013; gate green
  (0 warnings, 386 tests, 0 failed, format clean). Box ticked.
- Phase 5.5.2: 2027-01-01, `b6da38d`. `ISlackClient.SendMessageAsync`
  and `UpdateMessageAsync` now take a `SlackMessagePart` instead of a
  raw string. `SlackClient` maps Markdown segments to MarkdownBlock and
  PlainText segments to a SectionBlock with a plain TextObject, so
  calendar data (reminders, the slow-answer notice) creates no links or
  mentions (SLK-013), and always sets `Text` from the part's escaped
  text for mobile notifications (SLK-012); the ts return and the
  ANN-010 exception mapping are unchanged, and `chat.postMessage` and
  `chat.update` carry the same blocks and text. Existing callers wrap
  their text in one segment: LLM answers and the calendar-failure
  fallback as Markdown, the slow-answer notice and the reminders as
  PlainText (5.5.3/5.5.4 switch them to BuildAnswer/BuildReminder).
  `SlackClientTests` assert the exact request objects (block type and
  content, text, channel, thread, ts) for both send and update;
  `HandleSlackMessageTests` and `SendAnnouncementsTests` are ported to
  the part-typed contract. No SlackNet type leaks into Application.
  Gate green (0 warnings, 389 tests, 0 failed, format clean).
  Box ticked.
- Next up: phase 5.5.3 (answer send sequence via BuildAnswer), on the
  owner's go-ahead.
- Open questions: none.
