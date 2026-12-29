# Plan: Connect the bot to Slack

This task implements the basic connection to Slack, ensuring that the bot can respond to private messages and mentions in a specific channel with a fixed text.

## Phases

- [x] 1. Setup Configuration & Validation
    - Goal: Create strongly typed options for Slack configuration and validate them at startup.
    - Affected files: `src/SlackCalendarBot.Infrastructure/Configuration/SlackOptions.cs` (or similar), `src/SlackCalendarBot.Host/Program.cs`.
    - Verification: App fails to start if `BotToken` or `AppToken` are missing or have wrong prefixes.

- [x] 2. Application Logic for Replying
    - Goal: Create a slice that decides if a message should be replied to and what the text is, without depending on SlackNet types.
    - Affected files: `src/SlackCalendarBot.Application/Features/HandleSlackMessage/` (Request, Response, Handler, Service).
    - Verification: Unit tests for the business rules (SLK-001, SLK-004, SLK-005, SLK-010).

- [x] 3. Idempotency Service
    - Goal: Implement a simple in-memory cache to prevent duplicate replies to the same message.
    - Affected files: `src/SlackCalendarBot.Application/Abstractions/IMessageIdempotencyService.cs`, `src/SlackCalendarBot.Infrastructure/Slack/MessageIdempotencyService.cs`.
    - Verification: Unit tests confirming that the same channel+timestamp only allows one reply.

- [x] 4. Infrastructure: Slack Event Handlers
    - Goal: Implement `IEventHandler<AppMention>` and `IEventHandler<MessageEvent>` to map Slack events to Application requests and send replies.
    - Affected files: `src/SlackCalendarBot.Infrastructure/Slack/SlackMentionHandler.cs`, `src/SlackCalendarBot.Infrastructure/Slack/SlackMessageHandler.cs`, `src/SlackCalendarBot.Infrastructure/Slack/SlackClient.cs`.
    - Verification: Infrastructure tests mapping and calling the application slice.

- [x] 5. Host Integration
    - Goal: Wire everything together in `Program.cs` using `AddSlackNet`.
    - Affected files: `src/SlackCalendarBot.Host/Program.cs`.
    - Verification: Successful build and Startup validation.

- [x] 6. Comprehensive Testing
    - Goal: Ensure all scenarios described in the requirements are covered by tests.
    - Affected files: `tests/SlackCalendarBot.Application.Tests/`, `tests/SlackCalendarBot.Infrastructure.Tests/`.
    - Verification: `dotnet test` passes.

- [x] 7. Documentation & Finalization
    - Goal: Update `README.md` and provide `dotnet user-secrets` commands.
    - Affected files: `README.md`.
    - Verification: Documentation is clear and accurate.

## Status
- Completed all phases.
