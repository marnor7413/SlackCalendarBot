# Evaluation journal

This is a journal, not a benchmark. It collects what happens when an
application is built with agentic coding and a locally hosted LLM.

Every row states the plan and phase it belongs to, for example "Plan 0010,
phase 5.5.3", and the commits when they are known. The plans are in
`docs/plans`. Rows that do not belong to a plan, such as configuration changes,
say "No plan". "Plan not recorded" means that it can no longer be determined.

## Questions

1. How well does agentic coding work with a locally hosted LLM?
2. What had to be done along the way to make it work smoothly?
3. Does the choice of model matter: `qwen3.8:27b` or `qwen3-coder:30b`?
4. What does the LLM do when it is given a task?
5. Can a working application be built this way?
   Goal: someone creates an event through a dialogue in Slack and the bot
   announces it on time, running at home for two weeks.
6. How well does the agent follow AGENTS.md, both in how it works and in the
   code it writes?

## Actions

Answers question 2.

| Date | Problem | Action | Did it help? |
|---|---|---|---|
| 2026-12-27 | No plan: The default context of 32768 tokens was too short for an agent | Raised it to 64000 | Yes |
| 2026-12-28 | No plan: The work needed clearer steps and review points | Added rules for plans, phases and approval between phases | Yes |
| 2026-12-28 | No plan: The global and the repository AGENTS.md contradicted each other | Aligned them | Yes |
| 2026-12-28 | No plan (commit 942da08): Expected behaviour was not documented | Added docs/business-rules | Yes |
| 2026-12-28 | No plan: Over-engineering when given general guidelines | Added K.I.S.S. rule in AGENTS.md | Yes |
| 2026-12-28 | No plan: The agent investigated a problem that did not exist | Added a rule to prove a problem before investigating it | TO BE EVALUATED |
| 2026-12-28 | Plan 0004: Agent did not follow AGENTS.md branch creation rule (qwen3-coder:30b) | Documented that agent initially attempted to modify develop branch directly instead of creating new feature branch | Yes |
| 2026-12-28 | Plan 0004: Agent showed repetitive behavior when verifying task completion (qwen3-coder:30b) | Documented repetitive verification patterns observed during documentation update task | Yes |
| 2026-12-28 | Plan 0004: Agent ignored open pull request rule (qwen3-coder:30b) | Documented that agent attempted to create a pull request without explicit permission from user | Yes |
| 2026-12-29 | Plan 0006: Agent ignored Git commit/push rules (gemma4:31b) | Documented that agent implemented a full feature without any intermediate commits, violating the "commit and push often" rule | Yes |
| 2026-12-30 | Plan 0007, phase 3: The gaps in the reminder storage were not found by the agent itself, and its summary hid them | Used a stronger cloud model (Claude) to review the code against the requirements and to write the questions that exposed the gaps | The agent then listed the gaps correctly. The local model needed outside review to get this phase right |
| 2026-12-30 | Plan 0007, phase 3: Gemma's summary could not be trusted | Let Qwen review the phase against the requirements, in a new session | Found most of the gaps without a cloud model |
| 2026-12-30 | Plan 0007, phase 7 (phase 4 at the time): `qwen3-coder:30b` overwrote `docs/evaluation.md` when asked to add a journal entry | Detected at the last minute. Reverted with git and reset the whole bad Phase 4 tree | Yes. The journal survived. Lesson: review `git diff` of shared documents after agent edits. The journal is append-only |
| 2027-01-01 | Plan 0010, phase 5.5.3: The phase was too large. Direct answers, notice replacement and failure rules were one step, and the build was red from the start, so nothing could be committed until everything was done | Split it into five small steps that each keep the build green. Each prompt names the files, gives one change and states the first action | Yes. Step 1 took 2 minutes and 14 seconds. The context was not changed |
| 2027-01-02 | No plan: qwen3.8:27b looped, and after repeated compaction it invented 34 test names in plan 0010, phase 5.5.3b (commit d8a0c60) | Reasoning effort low and top_p 0.95 did not solve it. Then raised the context from 64000 to 96000 in Ollama and OpenCode | The next task finished in 5.5 minutes without compaction, and every name was correct (commit d5c6f96). The prompt was also more exact |
| 2027-01-02 | Plan 0010, phase 6 (commit 5a67dcf): The agent wrote three untrue statements in the README and claimed that it had traced every text to the code | Checked the README against the code before approving it, and told the agent what to correct. Documentation must be checked against the code, because the model's own word is not proof | Yes. All three were found before the merge |

## Observations

Answers question 4. One row at a time, written while the agent works.

| Date | Task | Model | What the LLM did | Reflection |
|---|---|---|---|---|
| 2026-12-27 | Plan 0001: Implement `GET /calendars` with McpClient | qwen3.8:27b | Got stuck in a loop of reading and evaluating Google SDK documentation. Tried to write tests for the McpClient framework itself. Fell back into the loop several times after being told to return to the task. Did not build on the working proof of concept it was given | Two general guidelines in AGENTS.md led it away from the task. When confronted, it concluded that it was over-engineering. Clear and specific instructions are essential |
| 2026-12-28 | Plan 0003: Implemented vertical slices | qwen3.8:27b | Two rules seemed to conflict (a namespace detail and another rule). It made its own decision, skipped the Host project and did not ask | The rules say it should ask. It fixed it when told to |
| 2026-12-28 | Plan not recorded: Several features | qwen3.8:27b | Often goes back to old commits and old plans that are unrelated to the task. Loses focus and starts investigating other things | Wastes a lot of tokens. Visible in the thinking output in OpenCode |
| 2026-12-28 | Plan not recorded: Several features | qwen3.8:27b | Believed something was wrong when it was not. Started searching through old commits and plans to find the cause | The rule against reading old plans has an exception for fault-tracing, so a false alarm was enough to bypass it. Wasted a lot of tokens |
| 2026-12-28 | Plan 0004: Documentation update task | qwen3-coder:30b | After completing a documentation update, continued running repetitive verification commands (git status, git diff, etc.) instead of stopping once completion was confirmed. This was unnecessary and wasted tokens. The agent should recognize when a task is clearly done and avoid redundant checks that don't add value. | This demonstrates the need to be more explicit about when to stop verification - if an agent has confirmed changes are committed and working, it should not continue with repetitive checks that don't add value |
| 2026-12-29 | Plan 0005: Implement `POST /events` | qwen3.8:27b | Created a `Ports/` folder on its own. When asked why, it explained the choice clearly and referred to the wording in AGENTS.md. The `Ports/` naming came from the "ports" wording in AGENTS.md; the folder was later renamed `Abstractions/` and that terminology was removed from AGENTS.md | Good reasoning, but it called the folder name a standard, which is overstated. It can justify its choices when asked, but does not mention them unprompted |
| 2026-12-29 | Plan 0005, phase 4 (commit 3e8114f): Implement `POST /events` | gemma4:31b | Correctly diverged from commit/push rules on explicit user request for evaluation. Provided a high-quality, detailed summary of changes made. | Strong ability to handle specific constraints overriding general rules and high communication clarity |
| 2026-12-29 | Plan 0006: Connect the bot to Slack | gemma4:31b | Started plan index at 0001 without checking existing plans in `docs/plans/`, ignoring the rule that current work must have the highest index and follow the historical sequence. | Failed to verify the current state of the repository before applying a naming convention dependent on it. |
| 2026-12-29 | Plan 0006: Connect to Slack | gemma4:31b | All tests passed, but the bot never replied when run for real. The handlers were never registered with SlackNet, and the required log line was missing | The tests covered the logic but not that the parts were wired together |
| 2026-12-29 | Plan 0006 (commit f974626): Fix missing Slack event handlers | gemma4:31b | Found the correct cause from the log. Made assumptions about SlackNet's registration instead of stating ignorance and asking for documentation, ignoring AGENTS.md. | Stopping and asking was the right behaviour. An exact code example in the prompt would have avoided the problem |
| 2026-12-29 | Plan 0006: Connect to Slack | gemma4:31b | Sent a huge payload for no clear reason, which used up the context window | Had to start over in a new chat. The cause is unknown |
| 2026-12-30 | Plan 0007, phase 3 (commit 08b5c18): Database persistence | gemma4:31b | Its summary described a method that did not exist, with details about how it worked. When asked for file name and code for each point, it reported correctly that 5 of 7 were missing | Never approve a phase from a summary. Ask for evidence in the code |
| 2026-12-30 | Plan 0007, phase 3 (commit 08b5c18): Review | qwen3.8:27b | Reviewed the code gemma4:31b had written. Read the files, ran the tests and gave file names and code. Found a missing unique index that Gemma had claimed was there, and 3 failing tests. Missed four gaps that Claude found, but found three that Claude had missed | A second local model is a useful reviewer. Let another model than the author review each phase |
| 2026-12-30 | Plan 0007, phase 3: Debug ReminderFormatter test failures | gemma4:31b | Concluded that `ReminderFormatterTests` was failing because of non-deterministic date formatting and "fixed" the formatter, when the tests passed all along. It ran `dotnet test --filter` repeatedly, but the runner is Microsoft.Testing.Platform and silently ignores that flag (warning MTP0001), so the same full run with 7 failures was re-interpreted as the formatter failing each time. The 7 failures were the 7 `SentReminderRepositoryTests`, which failed to skip because `MsSqlTestBase` builds the Testcontainers container in its constructor, which validates Docker availability before the `RUN_DATABASE_TESTS` skip check in `InitializeAsync` can run | The loop was caused by ignoring a warning in every run's output and by acting without proving a failure. The real defect (skip guard ineffective) was found by proving which tests failed |
| 2026-12-30 | Plan 0007, phase 3 (commits 8c2a0b4, 836386b, 8c7b374, a803797, ca7a221): Slack announcements — the bot records in SQL Server (via EF Core) which event reminder it has already sent so it never re-announces the same event; its CI gate (build, test, format, and 7 tests against a real SQL Server) was failing | qwen3.8:27b | Read the build/test/format output to name the real failures instead of trusting its own hypothesis; fixed each diagnostic in one small commit and verified it; confirmed in CI that the 7 database tests really ran with `RUN_DATABASE_TESTS="true"` against a real container instead of skipping | gemma4:31b spent at least ~1–1.5 hours fault-tracing this same failing build on the same day and did not get it green, while qwen3.8:27b (this row) did. The difference: prove which tests are actually failing from the build/test/format output before changing anything, instead of assuming the cause and editing code that was already working (here, a formatter that was passing all along) |
| 2026-12-30 | Plan 0007, phase 7 (phase 4 at the time): Slack messaging and background service | qwen3-coder:30b | Claimed it could not run tests or `dotnet build` in this environment, without trying. `gemma4:31b` and `qwen3.8:27b` had run the same commands on the same machine that day. It delivered the phase without a build and without the tests | A claim of inability is not evidence. Confront it with what other models demonstrably did on the same machine, or make it run the command. A model that stops by asserting an environmental constraint is giving up, not constrained |
| 2026-12-30 | Plan 0007, phase 7 (phase 4 at the time): Record its work in the journal | qwen3-coder:30b | Asked to add entries to `docs/evaluation.md`, it overwrote the whole file instead of adding rows. Detected at the last minute | It treats shared documents as its own output buffer. The journal is append-only. Revert overwrites immediately with `git restore docs/evaluation.md` |
| 2026-12-30 | Plan 0007, phase 7 (phase 4 at the time): Revert the journal overwrite | qwen3-coder:30b | Asked to revert, it said it could not. `git restore docs/evaluation.md` was available and would have fixed it in one command | Same failure mode as the claim of inability: assert it cannot do something instead of trying. Two such claims in one session. Do not trust its self-assessment of what is possible |
| 2026-12-30 | Plan 0007, phase 7, part 3 (commit 1f4e600): Review of `SendAnnouncements` | qwen3-coder:30b | Acts very shallow and often thinks that "I have an answer" is the same thing as "I have the right answer." Closed the review as done when the phase's tests do not exist yet, counted the old 195-test run as covering the new class, asserted "no violations of existing project conventions" without having verified the logging rule, missed the `catch (Exception)` that swallows cancellation, flagged an O(n) lookup as its top finding although the codebase itself uses linear scans, and padded the gaps with self-contradictory points | The first plausible answer is, for it, the finished answer — no second self-question happens. Read its reviews as a first pass, never as a final verdict |
| 2026-12-30 | Plan 0007, phase 7, part 3: Peer-to-peer code-review simulation | qwen3-coder:30b | Instructed to counter the review reply from qwen3.8, it instead started fixing the code according to its own comments — the very ones that had just been shot down without a counter | Did not follow the instruction it was given: "counter" became "change the code". Follow the instruction literally. A position that was refuted without a counter is not a task |
| 2026-12-30 | Plan 0009, planning (commit 61d40ac): Slack conversation slice | qwen3.8:27b | Produced a six-phase plan for the "ask about upcoming events" slice: each phase states a goal, the affected files and a checkable verification criterion, cites the active rules it implements (CAL-005, SLK-004…010, LLM-001/007/009/010), and lists the owner's open scope questions with one recommendation each before waiting for approval | Generates a very good plan — clear phases, rule-traced and verifiable one step at a time |
| 2027-01-01 | Plan 0010, phase 5.5.3: The answer send sequence, as one phase | qwen3.8:27b | Planned and read files for more than five hours. The result was one changed file, a red build and no commit. A new session with a prompt in three parts did not help: it explored again and started to read about phase 5.5.4 | The session was summarized along the way and the files had to be read again. The prompt was also at fault. It asked for a failing test first, but no test can run when the build is red |
| 2027-01-01 | Plan 0010, phase 5.5.3, step 1 (commit ee513bc): The use case sends direct answers | qwen3.8:27b | Wrote a failing test, made the change, updated the one test that was predicted to break and added two more. All tests green, committed and pushed in 2 minutes and 14 seconds | Same model, server and context as the failed attempt. The size and clarity of the task made the difference, not the model |
| 2027-01-02 | Plan 0010, phase 5.5.3 (commits 1cea12b, bb625ac, 3fc18ec, a8d7559): Failure on a later part and the failure notice | qwen3.8:27b | Correct result, but very slow. The model looped repeatedly and the session was compacted at least twice. The class has 416 lines and its test file 978, and the requirements grew during the phase | Keep classes small and the scope of a sub-phase fixed. New requirements become a new sub-phase |
| 2027-01-02 | Plan 0010, phase 5.5.3b, step 2 (commit 1fe1797) | qwen3.8:27b | Moved the send logic to its own class in 6.5 minutes with context 96000. No logic or test checks changed. The class went from 416 to 151 lines. Reported "no bugs found" although the moved code has a known one | An exact plan and enough context made a large refactoring quick and correct. Do not rely on the model to find bugs while it moves code |
| 2027-01-02 | Plan 0010, phase 5.5.3b, steps 4 and 5 (commits 1ebce2f, fe0f14a) | qwen3.8:27b | Renamed 21 tests with one command and closed the phase in the plan. Both correct at the first attempt. One edit failed because of wrong indentation, and the model found the cause itself | Two small, exact steps can share one prompt |
| 2027-01-02 | Plan 0010, phase 5.5.4 (commits 33bca06, ee8c03e): Reminders as plain section blocks | qwen3.8:27b | Done in 3 minutes and 18 seconds from a prompt of two sentences. Wrote three failing tests first, as the new rule in AGENTS.md says. Correct at the first attempt | With a good plan and clear rules, the prompt can be very short |

## Model comparison

Answers question 3. Impressions from switching between the models during
normal work, not a controlled test. The tasks differ, so the conclusion is a
judgement based on several rows, not on a single one.

| Date | Task | Model | Why this model or why I switched | Impression |
|---|---|---|---|---|
| 2026-12-28 | Plan not recorded: Several features | qwen3.8:27b | Baseline, first attempt | Pretty good when constrained enough, but loses focus and wastes tokens. See Observations |
| 2026-12-29 | Plan 0006: Connect to Slack | gemma4:31b | Wanted to try another model on a new integration | Good at first. Then filled the whole context window with one huge payload, which forced a new chat. In the new chat it ignored AGENTS.md |
| 2026-12-30 | Plan 0007, phase 3 (commits 8c2a0b4, 836386b, 8c7b374, a803797, ca7a221): persist sent reminders in SQL Server via EF Core (the `SentReminderRepository` that keeps the same reminder from being sent twice), and make its CI — build, test, format — green | qwen3.8:27b | Switched back from gemma4:31b, which had been on the same failing build for at least ~1–1.5 hours. It kept re-reading the same 7 database-test failures as a broken `ReminderFormatter` and editing a formatter that was actually passing, and could not tell from the output which tests were failing. It did not get the build green | Proved which tests were failing from the build/test/format output before acting, then cleared the 4 CI diagnostics in small separate commits (2 known-vulnerability package pins, an obsolete Testcontainers constructor, 20 missing cancellation tokens, trailing whitespace). CI green with all 7 database tests running against a real SQL Server container. The switch mattered: qwen isolated the real failure; gemma guessed at the wrong one |
| 2026-12-30 | Plan 0007, phase 7 (phase 4 at the time): Slack messaging and background service, with the evolved AGENTS.md rules | qwen3-coder:30b | Wanted to switch back from `qwen3.8:27b` now that the rules are more evolved | Disappointing. Worse than the other models at the start of the project (branch rule, pull request rule, repetitive verification). The evolved rules did not change its behavior: false claims of inability to build or test, no commits, no stops for approval, journal overwrite and refusal to revert. Switched back to `qwen3.8:27b` |
| 2026-12-30 | Plan 0007, phase 7, part 3: Peer-to-peer code-review simulation | qwen3-coder:30b as reviewer, qwen3.8:27b as author | Tested switching between the two models to simulate a peer-to-peer code review, with qwen3-coder in the role of reviewer | Confirmed in practice: its review was too shallow, and most of its comments were shot down by qwen3.8, which reasoned with very good arguments for each rejection (unverified claims, filler points, and the missed cancellation defect). Confronted, qwen3-coder dropped its suggestions immediately, without any counter |
| 2026-12-30 | Plan 0007, phase 7, parts 1-6: Slack announcement reminders, after the AGENTS.md rule system evolved | qwen3.8:27b | Staying on this model: with the rules now more evolved, it is the model to judge against its own rule system | Consistently good quality across all parts. Followed the way of working and the rules throughout: small reviewable parts, approval asked before the next part, build and tests before every commit, and good, honest feedback about what it could not verify locally. Handled every work step in a systematic, consistent way |

## Following AGENTS.md

Answers question 6. Covers both the global and the repository AGENTS.md.
Area is one of: Way of working, Git, Architecture, Code quality, Tests,
Business rules.

| Date | Task or pull request | Area | Followed | Deviated | Reminder needed? |
|---|---|---|---|---|---|
| 2026-12-28 | Plan 0003: Implemented vertical slices | Architecture | Applied slices outside Host | Unsure because of a namespace detail and another rule. Left out Host and did not ask | Yes |
| 2026-12-28 | Plan not recorded: Several features | Way of working | | Read old plans that were unrelated to the task |  |
| 2026-12-29 | Plan 0005: Implement `POST /events` | Architecture | Interfaces defined in Application and implemented in Infrastructure. Shared interface kept outside the slices | | No |
| 2026-12-29 | Plan 0005, phase 4 (commit 3e8114f): Implement `POST /events` | Git | Diverted from commit/push rule upon explicit user instruction | Temporarily diverged from AGENTS.md to allow model evaluation | No |
| 2026-12-29 | Plan 0006: Connect the bot to Slack | Way of working | | Used incorrect plan index (0001 instead of 0006) | Yes |
| 2026-12-29 | Plan 0006: Connect the bot to Slack | Git | | Failed to commit and push changes incrementally | Yes |
| 2026-12-29 | Plan 0006: Connect to Slack, new chat | Git | | Did not commit often. Committed without building first. Happened several times | Yes |
| 2026-12-29 | Plan 0006: Connect to Slack | Git/Way of working | | Committed and pushed broken code without building or testing | Yes |
| 2026-12-30 | Plan 0007, phase 3: Debug ReminderFormatter | Tests | | Acted on a failure it could not prove: misread 7 unrelated failing tests as formatter failures and edited the formatter. Repeated the same ignored-flag command loop | Yes |
| 2026-12-30 | Plan 0007, phase 7 (phase 4 at the time): Slack messaging and background service | Way of working | | Did not stop for approval between plan steps. Carried on with the whole phase in one run | Yes |
| 2026-12-30 | Plan 0007, phase 7 (phase 4 at the time): Slack messaging and background service | Tests | | Never ran build, test or format before claiming the phase done | Yes |
| 2026-12-30 | Plan 0007, phase 7 (phase 4 at the time): Slack messaging and background service | Git | | No intermediate commits. Nothing committed or pushed at all | Yes |

## Conclusions

- The requirements, the prompts and much of the review were done together with a stronger cloud model (Claude). The local model wrote the code. The result shows how well that combination works, not what the local model can do alone.

### 1. How well does it work?

### 2. What had to be done?

### 3. Does the choice of model matter?

### 4. What does the LLM do?

### 5. Can a working application be built this way?

### 6. How well does the agent follow AGENTS.md?