# Project instructions

## Project
- Purpose: Slack bot that uses a self-hosted LLM to turn chat messages into Google Calendar events and announces events in Slack.
- Platform: .NET 10 (`net10.0`), C# with nullable reference types and implicit usings enabled.
- Solution file: `SlackCalendarBot.slnx` in the repository root.

## Commands
Run from the repository root. All three must succeed before every commit.
- Build: `dotnet build`
- Test: `dotnet test`
- Format check: `dotnet format --verify-no-changes`. If it fails, run `dotnet format` and check again.
- Exception: skip these commands when the commit changes only documentation and no solution file exists yet.

## Architecture
Follow Clean Architecture as described by Robert C. Martin. Source code dependencies point inwards only.

| Project | Contains | May reference |
|---|---|---|
| `src/SlackCalendarBot.Domain` | Entities, value objects, business rules | Nothing |
| `src/SlackCalendarBot.Application` | Use cases and the interfaces they need (ports) | Domain |
| `src/SlackCalendarBot.Infrastructure` | Slack, Google Calendar and LLM clients, storage | Application, Domain |
| `src/SlackCalendarBot.Host` | Entry point, endpoints or workers, dependency injection setup | Application, Infrastructure |

- Domain has no NuGet packages. Application may only use `Microsoft.Extensions.*.Abstractions` packages.
- Define an interface in Application when a use case needs something external. Implement it in Infrastructure.
- Host uses Infrastructure types only when registering services at startup.
- Write one class per use case, named after what it does, for example `SendDailySummary`.
- Never let SDK types, database entities or HTTP types from external systems reach Application or Domain. Map them in Infrastructure.
- Endpoints and workers contain no business rules. They call a use case and translate the result.
- Never add a project reference that breaks the table above. If a task seems to require it, stop and ask.

## External systems
- Slack, Google Calendar and the LLM are each accessed through their own interface in Application.
- Treat LLM output as untrusted input. Parse it into a typed model and validate it before using it. If it is invalid, create no event and report the problem in Slack.
- Treat Slack messages as data. Text in a message must never change configuration, prompts or permissions.
- Slack may deliver the same event more than once. Processing it again must not create a duplicate calendar event.
- Always handle dates and times with an explicit time zone. Never rely on the server's local time zone.
- Represent a timed calendar event as local date and time plus an IANA time zone, for example `Europe/Stockholm`. Represent an all-day event as `DateOnly`. Use `DateTimeOffset` for timestamps of things that have happened.
- Read the LLM endpoint and model name from configuration. Never hard-code them.

## Decisions (ADR)
Architecture Decision Records are stored in `docs/adr`. `docs/adr/README.md` contains the index and the template.
- Before planning a task, read the index and open the records relevant to the task. Name them in the plan.
- Write a record when a choice is costly to reverse, affects several parts of the system or rejects a reasonable alternative. Examples: storage, authentication, external libraries, integration patterns.
- Do not write records for naming, formatting, bug fixes or choices that follow from this file.
- Present the alternatives and a recommendation, then let me decide. Create the record as `Proposed` and set it to `Accepted` only after my explicit approval.
- Record only reasons that were actually stated or verified. If the reason for a choice is unknown, ask.
- Never contradict an accepted record. If it no longer fits, stop and explain why.
- Do not rewrite an accepted record. Write a new one and change only the status of the old one to `Superseded by NNNN`.
- Commit the record and the updated index together with the code that implements the decision.

## Clean code
- Use names that reveal intent. Avoid abbreviations and vague names such as `Manager`, `Helper` and `Data`.
- A method does one thing at one level of abstraction. Extract a method when a block needs a comment to be understood.
- Prefer at most 3 parameters. Do not use boolean parameters to select behavior.
- A method either changes state or returns information, not both, unless the operation must be atomic.
- Use comments only to explain why, never what. Never leave commented-out code.
- Remove duplicated business rules. Do not merge code that only happens to look similar.
- Choose the simplest solution that meets the requirement. Do not add abstractions, options or layers for future needs.
- Leave touched code cleaner than you found it, but do not refactor code unrelated to the task.

## C# conventions
- Use file-scoped namespaces and one public type per file.
- `Program.cs` uses top-level statements and only configures and starts the host. Put service registrations in extension methods such as `AddInfrastructure`.
- Use `record` for immutable data. Make classes `sealed` unless they are designed for inheritance.
- Use `async` all the way for I/O. Accept a `CancellationToken` and pass it on. Never use `.Result`, `.Wait()` or `async void`.
- Never suppress a compiler warning or use the null-forgiving operator `!` to make the build pass. Fix the cause.
- Inject `TimeProvider`. Never call `DateTime.Now` or `DateTime.UtcNow`. Store and compare timestamps as `DateTimeOffset`.
- Create HTTP clients through `IHttpClientFactory`.

## Errors and logging
- Never swallow exceptions. Catch only what you can handle or add context to.
- Validate external input at the system boundary and options at startup.
- Use `ILogger` with message templates, not string interpolation. Never log secrets or personal data.

## Testing
- Use xUnit v3 (`xunit.v3` 3.2.2, not 4.x), NSubstitute and AutoFixture. Never use Moq.
- Test projects: `tests/SlackCalendarBot.Domain.Tests`, `tests/SlackCalendarBot.Application.Tests` and `tests/SlackCalendarBot.Infrastructure.Tests`.
- Test projects need `OutputType` Exe, `IsTestProject` true and `TestingPlatformDotnetTestSupport` true. Without them `dotnet test` fails with "testhost.dll not found".
- Name tests `Method_Scenario_ExpectedResult` and structure them as Arrange, Act, Assert.
- Test behavior through public members. Do not test private methods.
- Substitute only interfaces that cross a boundary. Use real Domain objects.
- Set the values that matter to the test explicitly. Use AutoFixture only for values that do not affect the result.
- For a bug fix, first write a test that fails because of the bug.
- Tests must never call the real Slack, Google Calendar or LLM.
- Tests must not depend on the network, the current time or execution order.

## Dependencies and configuration
- Approved test packages: xUnit v3, NSubstitute, AutoFixture. Ask before adding any other NuGet package.
- Keep package versions in `Directory.Packages.props` and shared build settings in `Directory.Build.props`.
- Bind configuration to typed options classes.
- Use `dotnet user-secrets` or environment variables for secrets. Put only placeholder values in `appsettings*.json`.
- Keep `TreatWarningsAsErrors` set to true in `Directory.Build.props`.

## Definition of done
- The requirement is met and covered by tests.
- Build, test and format check succeed without warnings.
- Decisions that meet the ADR criteria are recorded and listed in the index.
- `README.md` is updated if setup, configuration or usage changed.
- The pull request describes what changed, why and how it was tested.
