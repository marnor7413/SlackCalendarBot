# SlackCalendarBot
Slack bot that uses a self-hosted LLM to turn chat messages into Google Calendar events and announces events in Slack. Built with .NET as an experiment in agentic coding with OpenCode.

Current state (walking skeleton): the host exposes `GET /calendars`, `GET /events` and `GET /healthz` over HTTP and talks to Google Calendar through the Calendar MCP server. Slack integration, the LLM and event creation come in later iterations.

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

## Prerequisites

- .NET 10 SDK.
- A Google Cloud project with the Calendar API and the Calendar MCP server enabled, and an OAuth client secret JSON file (`client_secret.json`) for a desktop application.
- Keep the secret file and the token cache out of the repository — `.gitignore` already excludes `client_secret*.json`, `token.json` and `tokens/`.

## Configuration

The host binds the `Calendar` configuration section:

| Key | Required | Meaning |
|---|---|---|
| `Calendar:ClientSecretPath` | Yes | Path to the OAuth client secret JSON file |
| `Calendar:TokenStorePath` | Yes | Directory where the cached Google OAuth token is stored |
| `Calendar:McpEndpoint` | Yes | Url of the Google Calendar MCP endpoint, e.g. `https://calendarmcp.googleapis.com/mcp/v1` |
| `Calendar:TimeZone` | No | IANA time zone used when a calendar does not declare its own (default `Europe/Stockholm`) |
| `Calendar:CalendarId` | Yes | The single calendar read by `GET /events`, e.g. `primary` or a calendar id from `GET /calendars` |
| `Calendar:DaysAhead` | No | How many days into the future `GET /events` reads (default `30`, minimum `1`) |

Set them via environment variables (`__` separates sections, works locally and in Kubernetes):

```sh
export Calendar__ClientSecretPath=/path/to/client_secret.json
export Calendar__TokenStorePath=/path/to/tokens
export Calendar__McpEndpoint=https://calendarmcp.googleapis.com/mcp/v1
```

or, for a local run, via user secrets (same keys, no `__`):

```sh
dotnet user-secrets set --project src/SlackCalendarBot.Host "Calendar:ClientSecretPath" "/path/to/client_secret.json"
dotnet user-secrets set --project src/SlackCalendarBot.Host "Calendar:TokenStorePath" "/path/to/tokens"
```

The configuration holds paths and urls only — never the client secret itself; it stays in its own file and is never logged. `src/SlackCalendarBot.Host/appsettings.json` ships placeholder values; a missing required key fails startup and names the key.

## Running

```sh
dotnet run --project src/SlackCalendarBot.Host   # via launchSettings.json: https://localhost:49786, http://localhost:49787
```

Local ports come from `src/SlackCalendarBot.Host/Properties/launchSettings.json`; the `Now listening on:` console lines show the effective addresses. In other settings (containers, Kubernetes) the port is set through `ASPNETCORE_URLS`. For local checks use the http URL, e.g.:

```sh
curl http://localhost:49787/calendars
```

| Endpoint | Response |
|---|---|
| `GET /healthz` | `200` (liveness probe for Kubernetes) |
| `GET /calendars` | `200` with a JSON array of `{id, name, description, timeZone}`, or `500` with `ProblemDetails` |
| `GET /events` | `200` with a JSON array of `{id, summary, description, location, status, start, end}` from `Calendar:CalendarId`, covering now until `Calendar:DaysAhead` days ahead (first 100 events per page, or `500` with `ProblemDetails`) |

`start` and `end` of a **timed event** are `{date: "yyyy-MM-dd", time: "HH:mm", timeZone: "Europe/Stockholm"}` — local time plus the IANA time zone, because a UTC offset changes with daylight saving time. **All-day events** have only `{date: "yyyy-MM-dd"}`: no time, no time zone. `status` is `confirmed`, `tentative` or `cancelled`.

The first successful `GET /calendars` opens the Google sign-in page in your browser; it asks for read access to the calendar list and read/write access to events (needed for the upcoming event creation). The token is cached under `Calendar:TokenStorePath` and reused on later runs.

Failures:

- Missing required configuration key → startup failure naming the missing keys.
- Missing or unreadable secret file → `500` `ProblemDetails` naming only `Calendar:ClientSecretPath`.
- MCP error → `500` `ProblemDetails` with the MCP error text, no stack traces.

## Development commands

Prerequisite: .NET 10 SDK. Run from the repository root:

```sh
dotnet build   # must succeed without warnings
dotnet test
dotnet format --verify-no-changes
```
