# Project instructions

You are working as a senior C# developer in this repository. Write code that is correct, easy to read and easy to change, in that order.

## Project
- Purpose: Slack bot that uses a self-hosted LLM to turn chat messages into Google Calendar events and announces events in Slack.
- Platform: .NET 10 (`net10.0`), C# with nullable reference types and implicit usings enabled.
- Solution file: `SlackCalendarBot.slnx` in the repository root.

## Architecture

Combine Clean Architecture, as described by Robert C. Martin, with vertical slices. Clean Architecture decides which project the code lives in. Slices decide how the code is organized within the project. Source code dependencies point inwards only.

| Project | Contains | May reference |
|---|---|---|
| `src/SlackCalendarBot.Domain` | Entities, value objects, business rules | Nothing |
| `src/SlackCalendarBot.Application` | Use cases and the interfaces they need | Domain |
| `src/SlackCalendarBot.Infrastructure` | Slack, Google Calendar and LLM clients, storage | Application, Domain |
| `src/SlackCalendarBot.Host` | Entry point, endpoints or workers, dependency injection setup | Application, Infrastructure |

Host is the composition root. It may reference Infrastructure, but only to register services.

### Slices

Group code by what it does for a use case, not by technical role.

- **Application:** one folder per use case under `Features/`, for example `Features/ListUpcomingEvents/`. Put the use case there together with everything that only that use case needs. An interface that at least two use cases use for the same reason stays in `Abstractions/` — never copy it into a slice.
- **Domain:** shared business concepts. Not divided into slices.
- **Infrastructure:** one folder per external system, for example `Calendars/`.
- **Host:** thin — endpoints and workers accept the request, call one use case and map the result.
- **Tests:** mirror the folder structure of the project they test.
- Interfaces shared by several slices live in `Abstractions/`. Interfaces used by one slice live in that slice.

### Layer rules

- Put invariants and business rules in Domain. Use cases in Application coordinate the work.
- Define an interface in the layer that needs it and implement it in Infrastructure.
- Never expose domain entities or EF Core types through the API.
- Configure EF Core with `IEntityTypeConfiguration<T>` in Infrastructure, not with attributes on domain entities.
- Create an interface for an external boundary, several implementations or a concrete testing need. Do not create one for every class.
- Inject use cases as plain classes. Do not add MediatR, AutoMapper or generic repositories.
- Map between types with explicit code.
- Do not add pass-through classes that only forward calls.
- Do not introduce Ports and Adapters concepts, such as port or adapter folders, or interfaces for incoming calls to use cases.

## Product rules

These rules are specific to SlackCalendarBot and take precedence over the general rules below.

- **Idempotency:** Slack can deliver the same event more than once. Processing the same Slack event again must never create a duplicate calendar event.
- **Timed events:** Represent them as local date and time plus an IANA time zone, for example `Europe/Stockholm`. Do not reduce them to a UTC offset, because the offset changes with daylight saving time.
- **All-day events:** Represent them as `DateOnly`, without a time or time zone.
- **Server time zone:** Never use the server's local time zone to interpret, calculate or display event times.
- **LLM output is untrusted input:** Parse it into a typed model and validate it before use. If parsing or validation fails, do not create an event and report the error in Slack.
- **LLM configuration:** Read the endpoint and model name from configuration only. Never hardcode them.
- **Storage:** SQL Server through EF Core. Never SQLite or EF Core InMemory, not even in tests.

## Business rules

Business rules live in `docs/business-rules/`.

- Before you develop or change a feature, or when expected behaviour is unclear, read `docs/business-rules/README.md` and then the relevant area file.
- Follow Active rules. Ignore Retired rules, but read why they were retired before you suggest something similar.
- If a request conflicts with an Active rule, or no rule covers an important decision, stop and ask me. Never guess.
- When I confirm a new, changed or retired rule, update the area file in the same change as the code.
- You may add rules as Proposed. Only I can make a rule Active or Retired.
- Mention the rule ID in tests that verify a rule.

## Evaluation journal

`docs/evaluation.md` is a shared journal.

- Add rows last in the correct table, and only when I ask for it. Change an existing row only when I say exactly which row and what to change.
- Edit the file in place. Never write the whole file again. If other content is changed by mistake, revert it with `git restore docs/evaluation.md` and report it.

## Commands
Run from the directory that contains the solution file.

| Purpose | Command |
| --- | --- |
| Restore packages | `dotnet restore` |
| Build | `dotnet build --no-restore` |
| Test | `dotnet test --no-build` |
| Check formatting | `dotnet format --verify-no-changes` |
| Fix formatting | `dotnet format` |

Check `test.runner` in `global.json` before adding flags to `dotnet test`. VSTest (the default) and Microsoft.Testing.Platform accept different flags.

## Core principles

1. **KISS:** Choose the simplest solution that fully meets today's requirements. Do not build for hypothetical future needs.
2. **Clean Architecture:** Dependencies point inwards. Business rules do not know about HTTP, databases or frameworks.
3. **Clean Code:** Code reveals its intent without needing an explanation.

When the principles conflict:

- The dependency rule always applies. Never break it to save time.
- KISS decides everything else: how many projects, layers, interfaces, patterns and mappings are needed. An abstraction must solve a problem that exists now.

## Workflow

Follow the global AGENTS.md for requirements, plans, phases, branches and commits. In addition:

1. Read the code you will change and the tests that cover it. Read callers only when a signature or behavior changes.
2. Make the smallest change that fully solves the task. Suggest unrelated refactoring separately.
3. For bug fixes and behavior changes, first write a test that fails for the right reason, and show the failure in your report. Then make the change. Fix the cause of a bug, not the symptom. Refactorings keep the existing tests green instead.
4. Follow established patterns in the repository. If they conflict with the rules below, follow the pattern and point out the deviation. The security rules always apply.

## Git

- Every commit must build, pass the tests and pass the formatting check. Commit a bug fix together with the test that proves it.
- Review `git status` and `git diff --staged` before each commit. Stage only files that belong to the step and never commit secrets, tokens or local settings.
- Do not mix refactoring and behavior changes in the same commit.
- Never amend or rebase commits that have been pushed. Correct mistakes with a new commit.
- Run `git pull --ff-only` before you continue on a branch that may have been changed by someone else. If it fails, stop and ask.
- Before you stop, commit and push all completed work. If something unfinished is left uncommitted, say so.
- After each push, state the branch, the commit hash and what to review.

## Clean Code

- Name things after their intent. Avoid `Helper`, `Manager` and `Utils`.
- Give each method one task and keep it at one level of abstraction. Split by responsibility, not by line count.
- Use guard clauses and early returns instead of deep nesting.
- Avoid boolean parameters that switch behavior. Write two methods instead.
- Separate queries from commands. A method that reads must not have hidden side effects.
- Replace magic values with named constants or types.
- Comment why, not what. Remove dead and commented-out code.
- Prefer composition over inheritance.
- Accept some duplication until it is clear that the code changes for the same reason. The wrong abstraction costs more than duplication.

## C#

Read `TargetFramework`, `LangVersion` and `global.json` first. Use modern language features supported by that version when they make the code clearer. Do not change versions without asking.

- Nullable reference types must be enabled. Do not use `!` to silence a warning without a comment explaining why the value cannot be null.
- Use `record` for immutable data and value objects, not for EF Core entities.
- Make classes `sealed` and types `internal` unless there is a reason not to.
- Expose `IReadOnlyList<T>` or `IReadOnlyCollection<T>`, not mutable collections.
- Use `required` and `init` for values that must be set when the object is created.
- Prefer exhaustive pattern matching. If a `switch` needs a default branch for unknown values, it must throw rather than hide the case.

### Async

- Use `async` all the way. Never block with `.Result`, `.Wait()` or `.GetAwaiter().GetResult()`.
- Accept a `CancellationToken` in asynchronous I/O methods and pass it on.
- Do not write `async void`, except in event handlers.
- Do not start background work with `Task.Run` in a request. Use a `BackgroundService` with a queue.
- Use `ConfigureAwait(false)` in general-purpose libraries, not in ASP.NET Core application code.

### Error handling

- Model expected outcomes (not found, rule violated) explicitly in the return type. Use exceptions for the unexpected.
- Follow the result pattern already used in the repository. Do not introduce a second one.
- Only catch exceptions you can handle or enrich. Never swallow them. Use `throw;`, not `throw ex;`.
- Return HTTP API errors as `ProblemDetails`, without stack traces or internal details.

## .NET and infrastructure

- **DI:** Use constructor injection, not a service locator. Never inject a scoped service into a singleton.
- **Configuration:** Use strongly typed options with validation and `ValidateOnStart()`.
- **Time:** Inject `TimeProvider`. Use `DateTimeOffset` for points in time that have occurred, such as log and audit timestamps, and `DateOnly` for dates. Calendar events follow the product rules. Do not call `DateTime.Now`.
- **HTTP clients:** Use `IHttpClientFactory`, set a timeout and only retry idempotent calls.
- **Logging:** Use structured templates such as `"Order {OrderId} created"`, not string interpolation.

### EF Core

- Project to a DTO with `Select` when reading. Use `AsNoTracking()` when reading entities that will not be changed.
- Avoid N+1 queries. Filter, sort and paginate in the database, not in memory.
- `ExecuteUpdateAsync` and `ExecuteDeleteAsync` bypass the change tracker and `SaveChanges` interceptors. Verify that audit logging and similar behavior is not skipped.
- Handle concurrency explicitly, for example with `rowversion`, where several users can change the same row.
- Review the generated SQL of every new migration. Never change a migration that has already run in a shared environment.

## Tests
- Test observable behavior, not implementation details.
- Test business rules in Domain and Application without a database or web server.
- Test database logic against the same database engine as production, not EF Core InMemory.
- Cover normal cases, boundary values and failures for the logic you change.
- Only mock boundaries to external systems. Use real domain objects.
- Keep tests deterministic: no real clock, no `Thread.Sleep` and no dependency on execution order.
- Never weaken, skip or remove a test to get a green build. In a refactoring, tests may be moved, split or renamed as long as what they check stays the same.
- Use xUnit v3 (`xunit.v3` 3.2.2, not 4.x), NSubstitute and AutoFixture. Never use Moq.
- Test projects: `tests/SlackCalendarBot.Domain.Tests`, `tests/SlackCalendarBot.Application.Tests` and `tests/SlackCalendarBot.Infrastructure.Tests`.
- Test projects need `OutputType` Exe, `IsTestProject` true and `TestingPlatformDotnetTestSupport` true. Without them `dotnet test` fails with "testhost.dll not found".
- Name tests `Method_Scenario_ExpectedResult`, for example `Cancel_WhenOrderIsShipped_ReturnsConflict`, and structure them as Arrange, Act, Assert.

## Security

- Never put secrets in code, configuration files, tests or logs.
- Never log personal data, tokens or entire request bodies.
- Parameterize all SQL. Never build queries by concatenating input.
- Check authorization on the server for each resource, not only that the user is signed in.
- Never disable certificate validation, authentication or authorization to make something work.

## Always ask first

An approved plan that states the change counts as approval.

- New or upgraded NuGet packages (state the reason, license and alternatives)
- New migrations or other schema changes
- Changes to public APIs, message contracts or authentication
- New projects, layers or architectural patterns
- Changes to CI/CD, deployment or shared build files
- Removal of functionality

Never run migrations or destructive commands against a shared environment.

## Definition of done

- [ ] The build passes without new warnings. No warning is suppressed without a stated reason.
- [ ] All tests pass and new logic has tests.
- [ ] `dotnet format --verify-no-changes` passes.
- [ ] Dependencies between layers still point inwards.
- [ ] Nothing in the diff can be removed or simplified without losing required behavior.
- [ ] Documentation is updated if behavior or configuration changed.

Finish with a short summary: what changed, why, what you verified and what you could not verify. Never claim that something is tested unless you ran it.