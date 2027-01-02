# SlackCalendarBot
A Slack bot that connects Google Calendar with Slack. Members talk to it in a Slack channel and a self-hosted LLM interprets what they write. Built with .NET 10 as an experiment in agentic coding with OpenCode and local models.

## Current state

| Feature | Status |
|---|---|
| Read events from Google Calendar | Done |
| Post reminders about upcoming events in Slack | Done |
| Answer questions about upcoming events in Slack | Done |
| Create events over HTTP (`POST /events`) | Done |
| Create events by talking to the bot in Slack | In progress |
| Change and delete events in Slack | Planned |

## Why this project exists

The bot is for a housing association, where the board posts reminders in Slack by hand today.

The main goal is to find out how well agentic coding works with a locally hosted LLM and how the model copes as the requirements and the codebase grow. This repository is the test case. Local models write most of the code. I set the requirements and review each pull request. The findings are collected in [docs/evaluation.md](docs/evaluation.md).

The setup: OpenCode in its own Proxmox VM and Ollama on an RTX 5090 (32 GB VRAM) with a context of 96000 tokens. The main model is `qwen3.8:27b`. `gemma4:31b` and `qwen3-coder:30b` have been tested for comparison.

## How it works

- **Slack:** the bot connects over Socket Mode and answers in the appointed channel when it is mentioned and in private messages.
- **Google Calendar:** events are read and created through the Calendar MCP server.
- **LLM:** Microsoft Agent Framework against Ollama. The LLM words the answers, while event data comes from the calendar and date calculations are done in code. If the LLM fails or takes too long, a fixed template is used instead.
- **SQL Server:** stores which reminders have been sent, so that the same reminder is not posted twice. It also stores the bot's own warnings and errors.

## Talking to the bot in Slack

Members ask the bot about the association's upcoming events: in the appointed channel by mentioning it, or in a private message, where they simply write the question. The LLM words the answer in the member's language — Swedish for a Swedish question, English otherwise. The events come from the calendar, and date calculations are done in code, not by the LLM or the calendar. The bot answers each question once and never answers other bots.

What the member sees:

- **A slow answer.** If the answer is not ready within three seconds, the bot first posts "Ett ögonblick, jag kollar..." and replaces that text with the answer when it is ready. In the channel the notice and the answer are in the thread of the question; in a private message they are in the conversation.
- **A long answer.** The member always gets the complete answer. If it does not fit in one Slack message, it continues in the next message in the same conversation; nothing is left out. In the channel the last message ends with a short note telling the member to mention the bot again, or write to it privately, to ask more.
- **A failed answer.** Two things count as a failure. If the LLM fails, takes too long, or its text is rejected, the member gets a fixed Swedish template instead — a short list of the upcoming events, or the note that there are none — in Swedish even when the question was in English. If the answer, or a part of it, could not be sent to Slack, or it is unclear whether it arrived, the member gets one fixed Swedish notice in the same conversation: "Något gick fel när jag skulle svara, så hela svaret kanske inte kom fram. Ställ gärna frågan igen." The answer is not sent again.

Two more fixed replies the member may see. If the bot does not understand the question, or it is about something other than the calendar, it replies with a fixed text saying what it can help with and an example question, in Swedish or English to match the question. If it cannot read the calendar, it replies with a fixed Swedish text asking the member to try again in a little while.

## Repository layout

Solution: `SlackCalendarBot.slnx` (`.NET 10`, Clean Architecture, dependencies point inwards only).

| Path | Purpose |
|---|---|
| `src/SlackCalendarBot.Domain` | Entities, value objects, business rules |
| `src/SlackCalendarBot.Application` | Use cases and the interfaces they need |
| `src/SlackCalendarBot.Infrastructure` | Slack, Google Calendar and LLM clients, storage |
| `src/SlackCalendarBot.Host` | Entry point, workers/endpoints, dependency injection setup |
| `tests/SlackCalendarBot.Domain.Tests` | Tests for Domain |
| `tests/SlackCalendarBot.Application.Tests` | Tests for Application |
| `tests/SlackCalendarBot.Infrastructure.Tests` | Tests for Infrastructure |

Shared build settings live in `Directory.Build.props`, central package versions in `Directory.Packages.props`. Project and dependency rules are defined in [AGENTS.md](AGENTS.md); the business rules the code must follow live in [docs/business-rules/README.md](docs/business-rules/README.md).

## Prerequisites

- .NET 10 SDK.
- A Google Cloud project with the Calendar API and the Calendar MCP server enabled, and an OAuth client secret JSON file (`client_secret.json`) for a desktop application.
- A Slack app with a bot token and an app-level token, see [Slack app](#slack-app).
- An [Ollama](https://ollama.com) server with the model downloaded, e.g. `ollama pull qwen3.8:27b`. The bot calls its OpenAI-compatible API.
- A SQL Server instance and a login for the bot's database. The schema is created with a migration, see [Database](#database).
- Keep the secret file and the token cache out of the repository — `.gitignore` already excludes `client_secret*.json`, `token.json` and `tokens/`.

### Slack app

Create the app at https://api.slack.com/apps with **Create New App > From scratch**. The bot uses Socket Mode, so no public URL is needed.

1. **Basic Information > App-Level Tokens:** generate a token with the scope `connections:write`. This is `Slack:AppToken` (`xapp-`).
2. **Socket Mode:** turn on **Enable Socket Mode**.
3. **OAuth & Permissions > Bot Token Scopes:** add the scopes in the table below.
4. **Event Subscriptions:** turn on **Enable Events** and add the events in the table under **Subscribe to bot events**.
5. **App Home > Messages Tab:** allow users to send messages from the messages tab. Without this, members cannot write to the bot in private.
6. **Install the app** to the workspace and copy the **Bot User OAuth Token**. This is `Slack:BotToken` (`xoxb-`). Reinstall the app if you change the scopes later.
7. Invite the bot to the appointed channel with `/invite @your-bot`. The channel ID is `Slack:ChannelId`.

| Bot scope | Bot event | Used for |
|---|---|---|
| `app_mentions:read` | `app_mention` | Reading messages that mention the bot in the channel |
| `im:history` | `message.im` | Reading private messages to the bot |
| `chat:write` | | Posting and updating messages |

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

The host also binds the `Slack` configuration section:

| Key | Required | Meaning |
|---|---|---|
| `Slack:BotToken` | Yes | Bot token (starts with `xoxb-`) |
| `Slack:AppToken` | Yes | App-level token (starts with `xapp-`) |
| `Slack:ChannelId` | Yes | ID of the appointed channel for mentions |

The host also binds the `Announcements` configuration section:

| Key | Required | Meaning |
|---|---|---|
| `Announcements:PollInterval` | No | How often the worker checks for reminders that are due (default `00:20:00`, stays well below an hour) |
| `Announcements:PreviewDays` | No | How many days ahead the worker looks for events to remind about (default `28`; wider than `Calendar:DaysAhead` because registration deadlines can fall before the event) |

The host also binds the `Llm` configuration section:

| Key | Required | Meaning |
|---|---|---|
| `Llm:Endpoint` | Yes | OpenAI-compatible endpoint of the local LLM server (Ollama), e.g. `http://localhost:11434/v1` |
| `Llm:Model` | Yes | Model used to word the reminders and to answer questions, e.g. `qwen3.8:27b` |
| `Llm:Timeout` | No | Time allowed per LLM call (default `00:00:30`); on timeout the fixed template is sent |
| `Llm:MaxCharacters` | No | Maximum length of the LLM text (default `300`); over length the fixed template is sent |

The host also binds the `LogSink` configuration section:

| Key | Required | Meaning |
|---|---|---|
| `LogSink:MinimumLevel` | No | Minimum level of the bot's own log lines stored in the database (default `Warning`); independent of the console's `Logging:LogLevel` |

The host also reads the `ConnectionStrings` configuration section:

| Key | Required | Meaning |
|---|---|---|
| `ConnectionStrings:SlackCalendarBot` | Yes | SQL Server connection string for the stored reminders. Missing key fails startup and names the key |


Set them via environment variables (`__` separates sections, works locally and in Kubernetes):

```sh
export Calendar__ClientSecretPath=/path/to/client_secret.json
export Calendar__TokenStorePath=/path/to/tokens
export Calendar__McpEndpoint=https://calendarmcp.googleapis.com/mcp/v1
export Calendar__CalendarId=primary
export Slack__BotToken=xoxb-your-bot-token
export Slack__AppToken=xapp-your-app-token
export Slack__ChannelId=C12345678
export Llm__Endpoint=http://localhost:11434/v1
export Llm__Model=qwen3.8:27b
export ConnectionStrings__SlackCalendarBot=Server=localhost;Database=SlackCalendarBot;User Id=sa;Password=your-password;TrustServerCertificate=True
```

or, for a local run, via user secrets (same keys, no `__`):

```sh
dotnet user-secrets set --project src/SlackCalendarBot.Host "Calendar:ClientSecretPath" "/path/to/client_secret.json"
dotnet user-secrets set --project src/SlackCalendarBot.Host "Calendar:TokenStorePath" "/path/to/tokens"
dotnet user-secrets set --project src/SlackCalendarBot.Host "Calendar:McpEndpoint" "https://calendarmcp.googleapis.com/mcp/v1"
dotnet user-secrets set --project src/SlackCalendarBot.Host "Calendar:CalendarId" "primary"
dotnet user-secrets set --project src/SlackCalendarBot.Host "Slack:BotToken" "xoxb-your-bot-token"
dotnet user-secrets set --project src/SlackCalendarBot.Host "Slack:AppToken" "xapp-your-app-token"
dotnet user-secrets set --project src/SlackCalendarBot.Host "Slack:ChannelId" "C12345678"
dotnet user-secrets set --project src/SlackCalendarBot.Host "Llm:Endpoint" "http://localhost:11434/v1"
dotnet user-secrets set --project src/SlackCalendarBot.Host "Llm:Model" "qwen3.8:27b"
dotnet user-secrets set --project src/SlackCalendarBot.Host "ConnectionStrings:SlackCalendarBot" "Server=localhost;Database=SlackCalendarBot;User Id=sa;Password=your-password;TrustServerCertificate=True"
```

The configuration holds paths and urls only — never the client secret itself; it stays in its own file and is never logged. `src/SlackCalendarBot.Host/appsettings.json` ships placeholder values; a missing required key fails startup and names the key.

### Local settings

A third option for local runs in the `Development` environment: an optional `appsettings.{environment}.user.json` in `src/SlackCalendarBot.Host`, next to `appsettings.json`. Any key in it overrides `appsettings.json` and `appsettings.{environment}.json`; user secrets, environment variables and command line arguments still win over it.

`dotnet run` uses the `Development` launch profile, so the local file is named:

```text
src/SlackCalendarBot.Host/appsettings.Development.user.json
```

Example:

```json
{
  "Llm": { "Model": "qwen3.8:27b" },
  "Logging": { "LogLevel": { "Default": "Debug" } }
}
```

The file is excluded from version control by `.gitignore` and is never copied to the published output. Use it for per-machine convenience values such as a log level or model name; keep secrets in environment variables or user secrets.

A corrupt file fails startup, and the error names the full path of the file. A file that belongs to another environment — `appsettings.Development.user.json` while running as `Production`, for example — is simply not read.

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
| `GET /events` | `200` with a JSON array of `{id, summary, description, location, status, start, end}` from `Calendar:CalendarId`, covering now until `Calendar:DaysAhead` days ahead, or `500` with `ProblemDetails` |
| `POST /events` | `201` with the created event `{id, summary, description, location, status, start, end}`, or `400`/`502`/`504`/`500` with `ProblemDetails` |

`start` and `end` of a **timed event** are `{date: "yyyy-MM-dd", time: "HH:mm", timeZone: "Europe/Stockholm"}` — local time plus the IANA time zone, because a UTC offset changes with daylight saving time. **All-day events** have only `{date: "yyyy-MM-dd"}`: no time, no time zone. `status` is `confirmed`, `tentative` or `cancelled`.

On Windows (CMD), create events using `curl` like this (adjust ports as needed):

**Timed event (with explicit time zone):**
```cmd
curl -X POST http://localhost:49787/events -H "Content-Type: application/json" -d "{\"summary\":\"Coffee with Gemma\",\"description\":\"Discussing LLMs\",\"location\":\"Cafe\",\"start\":{\"date\":\"2027-01-20\",\"time\":\"10:00\",\"timeZone\":\"Europe/Stockholm\"},\"end\":{\"date\":\"2027-01-20\",\"time\":\"11:00\",\"timeZone\":\"Europe/Stockholm\"}}"
```

**All-day event (using fallback time zone):**
```cmd
curl -X POST http://localhost:49787/events -H "Content-Type: application/json" -d "{\"summary\":\"Company Retreat\",\"start\":{\"date\":\"2027-02-10\"},\"end\":{\"date\":\"2027-02-12\"}}"
```

`GET /events` returns at most 100 events. The Calendar MCP server's `list_events` tool paginates its results, and its default page size is 100. The bot does not request a different page size and does not follow the response's `nextPageToken`, so the array is the first page of the window, not all events in the next `Calendar:DaysAhead` days. A calendar with more than 100 events in that window will leave some events out of the answer.

### Google sign-in

The first sign-in needs a browser: the first request to `GET /calendars` or `GET /events` opens the Google sign-in page in your default web browser and blocks until the sign-in completes. It asks for read access to the calendar list and read/write access to events (needed to create events). The token is then cached under `Calendar:TokenStorePath` and reused on later runs.

On a machine without a browser — a container, for example — the sign-in cannot be completed. Run the bot once on a machine where sign-in is done, then copy the token directory into the container's `Calendar:TokenStorePath`; from then on the container signs in with that cached token.

Treat the token directory like a password: it contains the cached Google OAuth token for the scopes requested above, and whoever can read it can use it to read and write the granted calendars. Keep it on trusted storage, out of the repository and out of world-readable locations.

### Authentication

The endpoints require no authentication and no authorization. Anyone who can reach the HTTP port can list the calendars of the signed-in account and read and create events in `Calendar:CalendarId`. Do not expose the host outside a trusted network; if it must be reachable from other machines, put it behind a reverse proxy that authenticates and authorizes the requests.

Failures:

- Missing required configuration key → startup failure naming the missing keys.
- Missing or unreadable secret file → `500` `ProblemDetails` naming only `Calendar:ClientSecretPath`.
- MCP error → `500` `ProblemDetails` with the MCP error text, no stack traces.

### Database

The bot stores its reminder state in SQL Server; the key is `ConnectionStrings:SlackCalendarBot` above. The schema ships as an EF Core migration — apply it once, and again whenever new migrations land:

```sh
dotnet tool install --global dotnet-ef --version '10.*'
dotnet ef database update --project src/SlackCalendarBot.Infrastructure --startup-project src/SlackCalendarBot.Host
```

The command needs the same `ConnectionStrings` value in scope as the app (environment variable or user secrets), and works without the bot running.

## Development commands

Prerequisite: .NET 10 SDK. Run from the repository root:

```sh
dotnet build   # must succeed without warnings
dotnet test
dotnet format --verify-no-changes
```