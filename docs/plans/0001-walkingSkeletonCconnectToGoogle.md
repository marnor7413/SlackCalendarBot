# Plan — Refactor walking skeleton into Clean Architecture

Branch: `feat/walkingSkeletonCconnectToGoogle` (base `f2b569f`).
Approved by Martin 2026-12-27, including `Microsoft.Extensions.Hosting` +
`Microsoft.Extensions.Http` as new packages.
2026-12-27: Martin confirmed the bot must answer Slack's requests AND post to
the channel when an event is due. Slack surface: Events API, i.e. an ASP.NET
Core web host. The due-event announcer is a later phase (`BackgroundService`
with a queue + Slack Web API, separate package approval then).
`TreatWarningsAsErrors`: left unset (not required by the current AGENTS.md; flagged only).

Scope: the skeleton's `calendars` command refactored from `Host/Program.cs` into
Domain → Application → Infrastructure → Host. No new functionality this iteration;
listing and creating events come after.

## Phases

- [x] **P0 — Repository prep**
  - `Application.csproj`: drop `ModelContextProtocol` (no Application code uses it;
    SDK packages don't belong in Application).
  - `Host.csproj`: add direct `ModelContextProtocol` reference so the spike
    keeps compiling; keep `Google.Apis.Auth` for the spike.
  - `Directory.Packages.props`: add `Microsoft.Extensions.Hosting`,
    `Microsoft.Extensions.Http`.
  - `.gitignore`: `client_secret*.json`, `token.json`, `tokens/`.
  - Verification: build, test, format green.
  - Commit: `chore: relocate calendar packages to owning projects`

- [x] **P1 — Domain ground floor**
  - `Domain/Calendars/Calendar.cs`: sealed record — `Id`, `Name`, `Description?`,
    `TimeZone` (IANA).
  - Remove the Domain `PlaceholderTests` (replaced by `CalendarTests`).
  - Deviation: MTP fails any test project with zero tests (exit 8, "No tests ran"),
    so the Application and Infrastructure `PlaceholderTests` are kept and get
    removed in P2/P3 when their real tests land.
  - Verification: build, test, format green.
  - Commit: `feat: add Calendar model`

- [x] **P2 — Application port + use case**
  - `Application/Ports/ICalendarClient.cs`: `ListCalendarsAsync(CancellationToken)`.
  - `Application/UseCases/ListCalendars.cs`: plain class, thin, one method.
  - `Application.Tests`: `ListCalendars_ReturnsCalendarsFromClient`,
    `ListCalendars_EmptyCalendarClientResult_ReturnsEmptyList`.
  - Verification: build, test, format green.
  - Commit: `feat: add ListCalendars use case`

- [x] **P3 — Infrastructure: Google credential + MCP client (trimmed)**
  - Approved 2026-12-27 trimmed to the working spike: no
    `AuthHeaderHandler`/`DelegatingHandler`, no `IHttpClientFactory`, no
    `GoogleCredentialProvider`, no structured-content branch; no
    `Microsoft.Extensions.Http`.
  - `Infrastructure.csproj`: add `ModelContextProtocol`, `Google.Apis.Auth`,
    `Microsoft.Extensions.Options.ConfigurationExtensions` (new pin 10.0.16);
    `InternalsVisibleTo` for the test project.
  - `CalendarOptions` (`ClientSecretPath`, `TokenStorePath`, `McpEndpoint`,
    `TimeZone` default `Europe/Stockholm`), validated via
    `OptionsValidationException` naming each missing key (never values),
    `ValidateOnStart`.
  - `McpCalendarClient : ICalendarClient`: the spike's exact sequence —
    `GoogleClientSecrets.FromStreamAsync` → `GoogleWebAuthorizationBroker`
    (PKCE, `calendar-owner`) → `GetAccessTokenForRequestAsync` per call →
    `McpClient.CreateAsync` + `list_calendars` → first `TextContentBlock`.
    Missing secret file → error naming `Calendar:ClientSecretPath` only.
    One `LogDebug` line, no calendar values.
  - `CalendarListParser`: pure static internal; maps `id`/`summary`/
    `description`/`timeZone`, skips entries missing `id` or `summary`,
    ignores unknown fields, falls back to default time zone, throws on
    malformed JSON or missing `calendars` array.
  - `AddGoogleCalendarInfrastructure()` extension.
  - `Infrastructure.Tests`: parser (8 tests) + options (3 tests), all offline;
    no test touches Google, MCP or the browser.
  - Deviation: options validation uses `PostConfigure` +
    `OptionsValidationException` because the .NET 10 `Validate` failure-message
    overload takes a static `string`, not a lambda.
  - Verification: restore, build, test (15/15), format green.
  - Commit: `feat(infra): add Google Calendar MCP client` (5473dbc)

- [x] **P4 — Host web app** (revised 2026-12-27: Events API web host, approved)
  - `Host.csproj`: switch to `Microsoft.NET.Sdk.Web` (ASP.NET Core framework
    reference, shared framework — no NuGet package); drop `Google.Apis.Auth`
    and `ModelContextProtocol` (spike code replaced by the P3 infrastructure).
  - `Host/Program.cs` (top-level statements): `WebApplication` builder,
    `AddGoogleCalendarInfrastructure(builder.Configuration)`;
    `GET /calendars` → JSON of id/name/time zone via a Host-owned `CalendarView`
    (domain types never exposed); failure → 500 + `ProblemDetails` with clean
    text (no stack traces, no internal details); `GET /healthz` for Kubernetes
    liveness probes.
  - `Host/appsettings.json`: placeholder values only (paths, endpoint url,
    time zone — no secrets).
  - `Directory.Packages.props`: drop the orphaned `Microsoft.Extensions.Hosting`
    and `Microsoft.Extensions.Http` pins (the latter orphaned by the P3 trim).
  - Verification: restore, build, test, format green + offline smoke run —
    `/healthz` → 200; `/calendars` with a missing secret file → 500
    `ProblemDetails` naming only the `Calendar:ClientSecretPath` key, no Google
    call; empty config key → startup failure naming the missing keys.
  - Deviation: `ListCalendars` registered at the composition root
    (`AddScoped`) — the console spike created it inline, the web host binds
    it via DI. Minimal-API binding of a non-primitive service parameter needs
    explicit `[FromServices]`.
  - Verified: build 0 warnings, test 15/15, format green, offline smoke
    (200 `/healthz`, 500 `/calendars` with clean `ProblemDetails`, no Google
    call, port released after shutdown).
  - Commit: `feat: rebuild Host around calendars as web host` (ea62890)

- [x] **P5 — Docs, clean-up, hand-off**
  - `README.md`: configuration table, env / user-secrets setup (paths only,
    never the secret), run command, endpoints and failure behavior (exit codes
    became HTTP statuses for the web host).
  - `docs/plans/calendar-mcp-del-a.md`: not present in the tree or in git
    history — nothing to delete (checked 2026-12-27).
  - Final verification: restore, build (0 warnings), test 15/15, format green;
    `git status` clean after commit.
  - Hand off to Martin with run instructions for a real Google round-trip.
  - Commit: `docs: document configuration and endpoints` (f15d2cc)

## Status

- All phases complete; PR #4 merged to `develop` 2026-12-28 (merge `bc2a7ab`)
- Real Google round-trip verified on Martin's machine 2026-12-28: `GET /calendars` →
  `200` with two calendars (`marnor.onegroup@gmail.com`, `Helgdagar i Sverige`),
  correct `{id, name, description, timeZone}` shape, IANA time zones, token cache
  reused on the second call
- Open questions: none
- Next iteration (new branch, new plan file): Slack Events API surface, LLM,
  event creation, due-event announcer
