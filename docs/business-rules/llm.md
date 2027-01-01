# Business rules: LLM

How the LLM speaks, what it may calculate, and which tools it has.

## Current rules

### LLM-001: Reply in the member's language
- Status: Active
- Added: 2026-12-30
- Rule: When the member writes to the bot in Swedish, the bot replies in Swedish; when the member writes in another language, the bot replies in English. The language is decided for each message, not remembered across the conversation.
- Why: Every member should be able to converse in the language they use, and the bot should stay easy to use for members who are not used to computers (SLK-007, SLK-008).

### LLM-002: Stored event text is always Swedish
- Status: Active
- Added: 2026-12-30
- Rule: Text that is stored on a calendar event is always Swedish, regardless of the language the member wrote in: the title, the description, and the registration deadline line (CAL-011).
- Why: Everything that is read back from the calendar, such as lists and reminders, stays consistent in one language (ANN-013).

### LLM-003: Channel announcements are always Swedish
- Status: Active
- Added: 2026-12-30
- Rule: Reminders and announcements in the channel are always Swedish, even if the bot has also been addressed in another language.
- Why: An announcement answers no one, and ANN-013 mandates Swedish reminder wording.

### LLM-004: The LLM implementation supports tools
- Status: Active
- Added: 2026-12-30
- Rule: The LLM implementation must support tools, so that capabilities such as LLM-005 and LLM-006 can be added without changing the conversation flow.
- Why: New capabilities should be easy to extend.

### LLM-005: Date and time calculations are done by a tool
- Status: Active
- Added: 2026-12-30
- Rule: The bot has a date and time tool that computes the number of days between two dates; adds or subtracts days, weeks or months to a date; gives the weekday of a date; adds or subtracts hours and minutes to a date and time, for example the end time from a start time and a duration; and the time between two points in time. All calculations use the configured time zone (`Calendar:TimeZone`), so the change between summer and winter time is handled.
- Why: A wrong date means that members miss the event, and daylight saving time changes the offset.

### LLM-006: Calculator tool
- Status: Active
- Added: 2026-12-30
- Rule: The bot has a calculator tool for addition, subtraction, multiplication, division, parentheses and percentages. Calculations use decimal, not floating point. Division by zero and invalid input return a clear error message to the LLM, not an exception.
- Why: Decimal arithmetic is exact for values such as money, and the error message can be told to the member in plain words (SLK-007, SLK-008) instead of a crash.

### LLM-007: The LLM never calculates
- Status: Active
- Added: 2026-12-30
- Rule: Event data comes only from the calendar. Dates, weekdays, times and sums are calculated by code, through LLM-005 or LLM-006, never by the LLM itself. If the bot does not know something, it says so instead of guessing.
- Why: A wrong date means that members miss the event, and the LLM could otherwise invent numbers.

### LLM-008: Which tool for which calculation
- Status: Active
- Added: 2026-12-30
- Rule: Dates and times always go through the date and time tool (LLM-005), never through the calculator. The calculator (LLM-006) is only used for numbers related to an event, for example the cost per person. General math questions are out of scope (LLM-009).
- Why: Mixing the two would make dates unreliable and keep the calculator inside the bot's purpose.

### LLM-009: Stay within the bot's purpose
- Status: Active
- Added: 2026-12-30
- Rule: For requests outside the bot's purpose, such as changing its tone, answering general questions like who is the president of the USA, searching the web, writing an application, or general math (LLM-008), the bot sends the fixed, owner-approved purpose-keeping reply in the member's language (LLM-001), telling what it can help with (SLK-008). Until creating events exists, also requests to create, change or delete events (LLM-012). The LLM decides whether a question is out of purpose and which language; the code sends the fixed text:
  - Swedish: Jag hjälper bara till med föreningens kalender. Fråga gärna om kommande händelser, till exempel: "Vilka händelser har vi närmaste 30 dagar?"
  - English: I only help with the association's calendar. Ask me about upcoming events, for example: "What events do we have in the next 30 days?"
- Why: The bot remains an assistant for the calendar events, and members should not expect it to do other work. A fixed text keeps the example of what the bot can do stable, and the reply is always the one the owner approved.

### LLM-010: Short and plain writing
- Status: Active
- Added: 2026-12-30
- Rule: Regardless of the language, the bot writes short and plain, without technical terms, and requires no commands (SLK-007, SLK-008).
- Why: Many members are not used to computers (formerly SLK-006).

### LLM-011: Text the code sends is always Swedish
- Status: Active
- Added: 2026-12-31
- Rule: Text the bot sends that did not come from the LLM is always Swedish — the template answer when the LLM is unavailable, times out, or its text fails validation, and the "Ett ögonblick, jag kollar..." note of SLK-009.
- Why: The language decision belongs to the LLM (LLM-001); when no LLM text exists, the code must pick a language, and Swedish keeps that text readable for every member, as with all other code-written texts (ANN-013, LLM-003).

### LLM-012: Creating, changing and deleting events is not possible yet
- Status: Proposed
- Added: 2026-12-31
- Rule: Until the bot can create, change or delete calendar events, a request to do so is out of purpose and gets the fixed purpose-keeping reply of LLM-009 in the member's language. The LLM must decide this like any other out-of-purpose question and answer with the exact OUT_OF_PURPOSE marker; the instructions name the create, change and delete case explicitly, with a concrete example, and list it as an OUT_OF_PURPOSE trigger case so the model cannot treat it as an event question.
- Why: In the live test of 2026-12-31 the bot answered a creation request from the event list, twice. The first instruction stated that creating was not possible, but the OUT_OF_PURPOSE trigger only covered questions about something other than events; the model answered from the event list instead. Creation does not exist yet, so the member should get the stable, owner-approved reply, and the trigger must name the case explicitly.

### LLM-013: Detail questions are answered directly
- Status: Proposed
- Added: 2027-01-01
- Rule: When the member asks about a detail of an event, such as its description, the bot answers that question directly in the member's language (LLM-001) instead of repeating the event list: it names the event, gives the stored detail when the event has one (LLM-002, LLM-007), and says plainly that it has none for events without that detail.
- Why: In the live test of 2026-12-31 the bot answered "har någon av dem en beskrivning?" with the same bare event list, and the owner asked for a freer, direct answer; the descriptions were also missing from the facts, leaving the LLM (LLM-007) no material to answer from.

## Retired rules
