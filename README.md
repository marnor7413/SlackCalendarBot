# SlackCalendarBot
Slack bot that uses a self-hosted LLM to turn chat messages into Google Calendar events and announces events in Slack. Built with .NET as an experiment in agentic coding with OpenCode.

## Repository layout

Solution: `SlackCalendarBot.slnx` (`.NET 10`, Clean Architecture, dependencies point inwards only).

| Path | Purpose |
|---|---|
| `src/SlackCalendarBot.Domain` | Entities, value objects, business rules |
| `src/SlackCalendarBot.Application` | Use cases and the interfaces (ports) they need |
| `src/SlackCalendarBot.Infrastructure` | Slack, Google Calendar and LLM clients, storage |
| `src/SlackCalendarBot.Host` | Entry point, workers/endpoints, dependency injection setup |
| `tests/SlackCalendarBot.Domain.Tests` | Tests for Domain |
| `tests/SlackCalendarBot.Application.Tests` | Tests for Application |
| `tests/SlackCalendarBot.Infrastructure.Tests` | Tests for Infrastructure |

Shared build settings live in `Directory.Build.props`, central package versions in `Directory.Packages.props`. Project and dependency rules are defined in `AGENTS.md`.

## Setup and commands

Prerequisite: .NET 10 SDK. Run from the repository root:

```sh
dotnet build   # must succeed without warnings
dotnet test
dotnet format --verify-no-changes
```
