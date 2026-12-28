# Evaluation journal

This is a journal, not a benchmark. It collects what happens when an
application is built with agentic coding and a locally hosted LLM.

## Questions

1. How well does agentic coding work with a locally hosted LLM?
2. What had to be done along the way to make it work smoothly?
3. Does the choice of model matter: `qwen3.8:27b` or `qwen3-coder:30b`?
4. What does the LLM do when it is given a task?
5. Can a working application be built this way?
   Goal: someone creates an event through a dialogue in Slack and the bot
   announces it on time, running at home for two weeks.
6. Are the instructions on code quality and architecture reflected in the code?

## Actions

Answers question 2.

| Date | Problem | Action | Did it help? |
|---|---|---|---|
| 2026-12-27 | The default context of 32768 tokens was too short for an agent | Raised it to 64000 | |
| 2026-12-28 | The work needed clearer steps and review points | Added rules for plans, phases and approval between phases | |
| 2026-12-28 | The global and the repository AGENTS.md contradicted each other | Aligned them | |
| 2026-12-28 | Expected behaviour was not documented | Added docs/business-rules | |

## Observations

Answers question 4. One row at a time, written while the agent works.

| Date | Task | Model | What the LLM did | Reflection |
|---|---|---|---|---|

## Model comparison

Answers question 3. Impressions from switching between the models during
normal work, not a controlled test. The tasks differ, so the conclusion is a
judgement based on several rows, not on a single one.

| Date | Task | Model | Why this model or why I switched | Impression |
|---|---|---|---|---|

## Instructions reflected in the code

Answers question 6.

| Date | Pull request | Followed | Broken |
|---|---|---|---|

## Conclusions

### 1. How well does it work?

### 2. What had to be done?

### 3. Does the choice of model matter?

### 4. What does the LLM do?

### 5. Can a working application be built this way?

### 6. Are the instructions reflected in the code?
