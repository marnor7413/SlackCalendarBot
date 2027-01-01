# Business rules

The business rules are the source of truth for **what** the system must do and **why**. Consult them when expected behaviour is unclear and before developing or changing a feature in a covered area.

## Index

| Area | File | Read when |
| --- | --- | --- |
| Calendar | [calendar.md](calendar.md) | Reading or creating calendar events |
| Slack | [slack.md](slack.md) | Interaction with members in Slack |
| Announcements | [announcements.md](announcements.md) | Announcing upcoming events in Slack |
| LLM | [llm.md](llm.md) | The LLM's language, calculations and tools |
| Logging | [loggning.md](loggning.md) | What gets recorded when the bot runs |

## Rule format

```
### CAL-001: Short title
- Status: Active
- Added: YYYY-MM-DD
- Rule: One clear, testable statement.
- Why: The reason behind the rule.
```

IDs use an area prefix (for example CAL, ANN) and a running number. An ID never changes and is never reused.

Statuses:

- **Proposed** — suggested, not confirmed. Do not implement it.
- **Active** — confirmed. Must be followed.
- **Retired** — no longer applies. Must not be followed.

Each area file has `## Current rules` (Proposed and Active) and `## Retired rules` at the bottom.

## Changing and retiring rules

- Never delete a rule. Git shows what changed, but the file must show why.
- To retire a rule, move it to `## Retired rules`, set `Status: Retired` and add `Retired: YYYY-MM-DD`, `Reason:` and, if there is one, `Replaced by: <ID>`.
- If the meaning of a rule changes, retire it and add a new rule. Fix typos and unclear wording directly.
