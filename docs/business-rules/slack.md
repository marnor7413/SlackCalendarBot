# Business rules: Slack

Rules for interaction with members in Slack.

## Current rules

### SLK-001: Where the bot answers
- Status: Active
- Added: 2026-12-29
- Rule: The bot answers only in the appointed channel and in private messages.
- Why: It must not appear where nobody asked for it.

### SLK-002: Only when mentioned
- Status: Active
- Added: 2026-12-29
- Rule: In the channel, the bot answers only messages that mention it. This also applies in threads.
- Why: It must not interrupt conversations or read messages not meant for it.

### SLK-003: Threads
- Status: Active
- Added: 2026-12-29
- Rule: In the channel, answers are written in a thread. Reminders are written directly in the channel.
- Why: Dialogues must not fill the channel, but everyone must see reminders.

### SLK-004: One answer per message
- Status: Active
- Added: 2026-12-29
- Rule: The bot answers each message once.
- Why: Double answers are confusing.

### SLK-005: Never answer bots
- Status: Active
- Added: 2026-12-29
- Rule: The bot never answers other bots or itself.
- Why: Two bots could otherwise answer each other endlessly.

### SLK-007: When something goes wrong
- Status: Active
- Added: 2026-12-29
- Rule: The bot says so in plain words and tells the member what to do. It never shows technical error messages.
- Why: Members must not think they did something wrong.

### SLK-008: When the bot does not understand
- Status: Active
- Added: 2026-12-29
- Rule: The bot tells what it can help with and gives an example.
- Why: Nobody should get stuck.

### SLK-009: Slow answers
- Status: Active
- Added: 2027-01-01
- Rule: If an answer takes more than 3 seconds, the bot first writes "Ett ögonblick, jag kollar..." and replaces that text with the answer when it is ready.
- Why: Members otherwise think the bot is broken and ask again.

### SLK-010: How to continue in a thread
- Status: Active
- Added: 2026-12-29
- Rule: Answers in a channel thread end with a short note that the member must mention the bot again, or write to it privately, to ask more.
- Why: The bot does not see messages that do not mention it.

### SLK-011: When the calendar cannot be read
- Status: Active
- Added: 2026-12-31
- Rule: If the calendar cannot be read when a member asks about events, the bot answers with a short plain message (SLK-007) asking the member to try again in a little while, and records the failure in the log (LOG-001). It never shows technical error messages.
- Why: The member must not think something is wrong on their side, and the owner must be able to see that a problem happened.

### SLK-012: Long answers
- Status: Active
- Added: 2027-01-01
- Rule: The member always gets the complete answer. If it does not fit in one Slack message, it continues in the next message in the same conversation. Nothing is left out.
- Why: A shortened answer can hide exactly what the member asked about.

### SLK-013: Never notify the whole channel
- Status: Active
- Added: 2027-01-01
- Rule: The bot never notifies everyone in the channel, for example through @channel, @here or @everyone. This applies to answers, reminders and all other messages, also when a member asks for it or when it is written in an event. An exception is only allowed if a separate active business rule states it, and the code then adds the notification, never the LLM.
- Why: Members who get unnecessary notifications turn them off and then miss the reminders.

### SLK-014: Tell the member when an answer fails
- Status: Active
- Added: 2027-01-02
- Rule: If the bot cannot send an answer, or a part of an answer, to a member, or it is unclear whether they received it, the bot tries once more, in the same conversation: "Något gick fel när jag skulle svara, så hela svaret kanske inte kom fram. Ställ gärna frågan igen." This message is always in Swedish, regardless of LLM-001. The answer itself is never sent again (ANN-010). If this send also fails, the bot only records it in the log (LOG-001).
- Why: Otherwise the member waits for an answer that never comes.

## Retired rules

### SLK-006: Plain language
- Status: Retired
- Added: 2026-12-29
- Rule: The bot writes short, plain Swedish without technical terms and requires no commands.
- Why: Many members are not used to computers.
- Retired: 2026-12-30
- Reason: The bot does not always write Swedish anymore; it replies in the member's language (LLM-001). The short and plain style requirement remains in LLM-010, regardless of the language.
- Replaced by: LLM-001 (language), LLM-010 (style)
