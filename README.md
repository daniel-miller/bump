# Bump

A status-page and observability platform built around a versioned-app registry. Bump tracks app versions, ingests RFC 7807 problem reports from client applications, probes services for uptime and latency, and publishes per-owner public status pages with outages, announcements, and email subscribers.

- **App version management.** Register an app, read its current version, and atomically bump major, minor, or patch.
- **Problem reporting.** Ingest RFC 7807 problem reports from clients, store them, and push each new problem to the alert contact through Pushover.
- **Uptime monitoring.** Probe HTTP services on a fixed interval, record per-bar uptime and latency, and roll up daily summaries. Three failed probes in a row (`Bump:Services:FailureThreshold`) open an outage, push an alert to the alert contact through Pushover, and email the board's subscribers; the same number of answered probes resolves an outage the prober opened and tells them both that the service is back. Alerts go by push rather than email so that a broken mail service cannot silence the monitor that would report it.
- **Outages and announcements.** Publish outage timelines and scheduled announcements, scoped globally or per owner.
- **Public status pages.** Compose per-owner or global status, served by a React SPA.
- **Subscribers.** Confirmed-opt-in email subscribers per owner, with per-board caps and one-click unsubscribe. An outage or announcement reaches a board's subscribers as one Clip dispatch, each with their own unsubscribe link.
- **Single sign-on.** Operators sign in through a SAML broker with their company account. Bump holds no passwords, and a list in its settings says who may look.

Built on .NET 10 (ASP.NET Core MVC), Dapper, Npgsql, Newtonsoft.Json, Serilog, Clip, and Pushover. Frontend is React + Vite + Tailwind, shipped as its own `Bump.Web` package: the SPA is the site root and the API is mounted under it at `/api`.

## Projects

| Project       | Description                                                                                       |
| :------------ | :------------------------------------------------------------------------------------------------ |
| `Bump.Api`    | Web API and host for the SPA. Runs DB migrations on boot and exposes all `/api/**` endpoints.     |
| `Bump.Sdk`    | Client library for reporting unhandled exceptions from .NET applications to `/api/problems`.      |
| `Bump.Worker` | Background service: monitor probing, alert digests, announcement scheduling, idempotency sweep.   |
| `web/`        | React + Vite + Tailwind SPA. Built into `web/dist` and packaged as `Bump.Web`.        |

## Requirements

- .NET SDK 10.0 or later (pinned via `global.json`).
- PostgreSQL 13 or later.
- Node.js 24+ and npm (pinned via `.nvmrc`).
- PowerShell 7+ (for the release build script).
- A Clip client and key (optional; required for subscriber confirmations and subscribers' outage and announcement emails). Clip is a mail broker in its own repository (`daniel-miller/clip`): Bump hands each email to it, and Clip sends it and keeps the outcome. Both hosts start without it and log a warning at boot; nothing is delivered until it is set. A local Clip in shredder mode takes Bump's email and sends nothing.
- A Pushover application token and user key (optional; required for outage alerts and problem digests to the alert contact). The worker starts without them and logs a warning at boot, and refuses to start with only one of the two.

## Getting started

### 1. Configure the database connection

Copy `config/appsettings.work.example.json` to `config/appsettings.work.json` and fill it in. The example carries every key both hosts require, so you find out what is missing once instead of one restart at a time.

`Bump.Api` and `Bump.Worker` both read `Bump:Database:ConnectionString`. Both projects link `config/appsettings.json` (committed defaults) and `config/appsettings.work.json` (gitignored local secrets) at build time. Edit `config/appsettings.work.json` or override via environment variable:

```bash
export Bump__Database__ConnectionString="Host=localhost;Port=5432;Database=bump_work;Username=postgres;Password=YOUR_LOCAL_PASSWORD"
```

Environment variables override `config/appsettings.json`, but not `config/appsettings.work.json` - that file is added last and wins. Production ships without it, so the variables above apply there.

Schema migrations in `db/migrations/*.sql` are applied automatically at API startup by `Migrator`. No manual `psql` step is required for new databases — but you can apply the files manually if you prefer:

```bash
psql -U postgres -d bump_work -f db/migrations/001-create-server.sql
# ...etc
```

### 2. Configure authentication

Bump uses three auth schemes, summarized in the Swagger description:

Both bearer keys ship empty in `config/appsettings.json` and the API refuses to start until they are set. That is deliberate: an empty Apps list silently `401`s every deploy pipeline, and an empty Problems key silently limits `/api/problems` to signed-in operators, so every SDK consumer stops reporting. Neither looks like a configuration error at the point it happens.

- **Apps bearer key** — `/api/apps/**`. Pre-shared keys from `Bump:Api:Security:Apps:ClientSecrets` (array).

  ```json
  {
    "Bump": {
      "Api": {
        "Security": {
          "Apps": {
            "ClientSecrets": [ "generate-a-long-random-string-per-client" ]
          }
        }
      }
    }
  }
  ```

- **Problems reporter key** - `POST /api/problems` only; anything else answers 403. Single pre-shared key from `Bump:Api:Hosting:ClientSecret`. Same key every `Bump.Sdk` consumer presents, so it is named identically on both sides of the exchange.
- **Problems read key** - `GET /api/problems` and `GET /api/problems/{id}` only. Any entry of `Bump:Api:Problems:ReadSecrets` (array, may be empty; no blank entry, and none equal to the reporter key). One per unattended reader.

  ```json
  {
    "Bump": {
      "Api": {
        "Hosting": { "ClientSecret": "change-this-to-a-real-key" }
      }
    }
  }
  ```

- **Operator session** - `/api/admin/**`, `/api/status`, and everything under `/api/problems`. A signed cookie, set by signing in at `/api/auth/sign-in`. State-changing requests must also carry an `X-Bump-Request` header, which the SPA sends and another site cannot. See the next section.

Public surfaces (`/api/health`, `/api/status/owners/**`, `/api/status/site`, `/api/status/global/announcements`, `/api/subscribers/confirm`, `/api/subscribers/unsubscribe`, `/api/swagger`) require no auth.

### 3. Sign in

Bump holds no passwords. `GET /api/auth/sign-in` sends the browser to a SAML broker ([daniel-miller/sso](https://github.com/daniel-miller/sso)), the person signs in with their company's identity provider, and the broker returns them to `/api/auth/ticket` with a single-use ticket. Bump exchanges the ticket for an email address, server to server.

Signing in is not the same as getting in. An address on `Bump:Operators:Allowed` is an operator, who sees and may change everything. Anyone else is told, by name, that they have no access. The list is checked against the session on every request, so once the API restarts with an address taken off the list, that person's session opens nothing.

```json
{
  "Bump": {
    "Operators": {
      "Allowed": [ "someone@acme.example" ],
      "SessionSecret": "at-least-32-random-characters",
      "Broker": {
        "BaseUrl": "https://sso.example.com",
        "Company": "acme",
        "Audience": "bump-live",
        "ClientSecret": "the secret the broker holds for bump-live",
        "ReturnUrl": "https://bump.example.com/api/auth/ticket"
      }
    }
  }
}
```

`Company` is the company's handle in the broker, and an address is believed only from that company. The broker has to know the audience too: its own settings list `bump-live` with the same secret, and with a return prefix that `ReturnUrl` sits under.

On a workstation there is no identity provider. Set `Bump:Operators:DevOperator` to an address, as the example work config does, and **Sign in** signs you in as that address. The API refuses to start with `DevOperator` set while `Release:Environment` is anything but `work`.

### 4. Run

```bash
dotnet run --project src/Bump.Api/Bump.Api.csproj
dotnet run --project src/Bump.Worker/Bump.Worker.csproj
```

The two hosts listen on different ports, set per host by `Bump:Api:Hosting:Urls` and `Bump:Worker:Hosting:Urls`. The example work config puts the API on `5135` (what `web/vite.config.ts` proxies to) and the worker on `8080`; committed defaults are `8080` and `8081` for deployment. `tools/start.ps1` runs both and writes pid files.

In another terminal, run the SPA in dev mode:

```bash
cd web && npm install && npm run dev
```

The Vite dev server serves at `http://localhost:5173`; the API allows it via `Bump:Api:AllowedOrigins`. Swagger UI is at `/api/swagger` — click **Authorize** and paste a bearer key (no `Bearer ` prefix) to exercise the bearer-protected endpoints.

## API

Every route below is shown at `/api`, where the deployment mounts the API. The route templates carry no prefix of their own: IIS supplies `/api` as the PathBase of a child application, and a development-only `UsePathBase` does the same job on Kestrel. Full request/response shapes are in Swagger (`/api/swagger`).

### Apps — `/api/apps` (Apps bearer)

| Method | Route                              | Description                                                                                |
| :----- | :--------------------------------- | :----------------------------------------------------------------------------------------- |
| POST   | `/api/apps`                        | Create an app. Required `owner` (an owner handle: every app belongs to one). Optional `version` (e.g. `"0.0.4"`); defaults to `0.0.1`. |
| GET    | `/api/apps`                        | List all apps.                                                                             |
| GET    | `/api/apps/{handle}`                 | Get one app, by its handle or a former handle (alias).                                    |
| DELETE | `/api/apps/{handle}`                 | Delete an app, by its current handle only. `409` while any service still belongs to it.    |
| GET    | `/api/apps/{handle}/version`         | Get the current version string. Accepts an alias.                                          |
| PATCH  | `/api/apps/{handle}/version`         | Set any subset of `major`, `minor`, `patch` to absolute values; unspecified parts unchanged. Accepts an alias. |
| POST   | `/api/apps/{handle}/version/bumps`   | Body `{ "level": "major"\|"minor"\|"patch" }`. Accepts an alias. `404` for an unknown handle: register the app first. |

An app's aliases are its former handles. Problem reports, the problem list's `appHandle` filter, and the version routes accept them, so a renamed app keeps hearing from repos that still send the old handle until they switch. Admin screens and deletes use the current handle only. Aliases are edited on the app's edit dialog.

### Problem reports — `/api/problems`

| Method | Route                  | Auth              | Description                                                                                  |
| :----- | :--------------------- | :---------------- | :------------------------------------------------------------------------------------------- |
| POST   | `/api/problems`        | Reporter key      | Ingest a problem report. Optional `appHandle` links the report to a Bump-managed app.          |
| GET    | `/api/problems`        | Read key or session | Query stored reports. Filters: `environment`, `appHandle`, `fingerprint`, `after`, `before`, `since`, `until`, `limit`, `offset`, `includeResolved`. An unknown parameter, app or environment answers 400. |
| GET    | `/api/problems/{id}`   | Read key or session | Get one stored report. `Accept: text/markdown` renders it for pasting into a bug tracker.      |
| POST   | `/api/problems/{id}/resolve`   | Session   | Mark one report resolved.                                                            |
| POST   | `/api/problems/{id}/unresolve` | Session   | Clear the resolved flag on one report.                                               |
| DELETE | `/api/problems/{id}`   | Session           | Permanently delete one report.                                                               |
| POST   | `/api/problems/delete` | Session           | Body `{ "problemKeys": [1, 2] }`. Permanently delete a batch, 500 keys max, in one statement. Returns `{ "deleted": n }`; keys already gone are not counted. |

### Auth - `/api/auth`

| Method | Route                | Description                                          |
| :----- | :------------------- | :--------------------------------------------------- |
| GET    | `/api/auth/sign-in`  | A page the browser visits. Sends it to the broker. Rate-limited per IP. |
| GET    | `/api/auth/ticket`   | Where the broker returns the browser. Exchanges the ticket and starts a session of `SessionHours`. Rate-limited per IP. |
| GET    | `/api/auth/session`  | Who is signed in, and whether they are an operator (`isOperator`). 401 when nobody is. |
| POST   | `/api/auth/sign-out` | End the session in this browser. The identity provider's own session is left alone. |

### Monitoring (Session)

| Group               | Routes                                                                                                  |
| :------------------ | :------------------------------------------------------------------------------------------------------ |
| Owners              | `GET/POST /api/admin/owners`, `GET/PATCH/DELETE /api/admin/owners/{handle}`, `GET/DELETE .../subscribers`. (Public `POST /api/owners/{handle}/subscribers` is the subscribe-form endpoint.) |
| Services            | `GET/POST /api/admin/services`, `GET/PATCH/DELETE /api/admin/services/{handle}`, `POST .../pause`, `POST .../resume`, `GET .../uptime`, `GET .../latency`. Creating a service requires `app`: every service belongs to an app. `PATCH` may rename the handle. |
| Outages             | `GET/POST /api/admin/outages`, `GET/PATCH /api/admin/outages/{id}`, `POST .../updates`, `POST .../resolve`. |
| Announcements       | `GET/POST /api/admin/announcements`, `PATCH/DELETE /api/admin/announcements/{id}`.                      |
| Apps                | `GET /api/admin/apps`, `GET/PATCH/DELETE /api/admin/apps/{handle}`. The bearer-keyed equivalents live at `/api/apps`. |

A service handle names the package the service deploys, lowercased with dots as hyphens: `Acme.Api` is `acme-api`. The live service takes the bare name, and a service in any other environment adds the environment as a suffix (`acme-api-test`), because handles are unique across all of Bump rather than per environment. A site with no package of its own is `<site>-www`. Renaming a handle keeps the service's history, which is stored against its internal key.

### Status — `/api/status`

| Method | Route                                            | Description                                  |
| :----- | :----------------------------------------------- | :------------------------------------------- |
| GET    | `/api/status`                                    | Global status, every owner. Admins only.     |
| GET    | `/api/status/owners/{handle}`                      | Per-owner status (services, outages).        |
| GET    | `/api/status/global/announcements`               | Active global announcements.                 |
| GET    | `/api/status/owners/{handle}/announcements`        | Active per-owner announcements.              |

### Subscribers — `/api/subscribers` (no auth, double-opt-in)

| Method | Route                          | Description                                          |
| :----- | :----------------------------- | :--------------------------------------------------- |
| POST   | `/api/owners/{handle}/subscribers` | Subscribe to an owner board (sends confirmation).   |
| GET    | `/api/subscribers/confirm`     | Confirm a subscription via the emailed token.        |
| POST   | `/api/subscribers/unsubscribe` | Unsubscribe via the emailed one-click token.         |

### Health

| Method | Route          | Description                                  |
| :----- | :------------- | :------------------------------------------- |
| GET    | `/api/health`  | Liveness probe (200 healthy / 503 unhealthy).|

## Error responses

All non-2xx responses use [RFC 7807](https://datatracker.ietf.org/doc/html/rfc7807) `application/problem+json`:

```json
{
  "title": "App not found",
  "status": 404,
  "detail": "No app with handle 'does-not-exist'."
}
```

Fields not relevant to a particular error are omitted.

## Rate limiting

Per-bearer-key fixed-window buckets. 429 responses include `Retry-After`.

- `/api/apps/*` — 120 requests per minute per API key.
- `/api/problems/*` — 600 requests per minute per API key.

## Idempotency

POST endpoints accept an optional `Idempotency-Key` header. Resending the same key with the same body replays the cached response (`Idempotent-Replayed: true`) instead of re-running the handler.

- The key is any string up to 255 characters; a UUID is fine.
- Cached responses are kept for 24 hours; `Bump.Worker` sweeps expired rows.
- Reusing a key with a different body is rejected with `422 Unprocessable Entity`.

Idempotency applies to:

- `POST /api/apps`
- `POST /api/apps/{handle}/version/bumps`
- `POST /api/problems`
- `POST /api/admin/outages`, `POST /api/admin/outages/{id}/updates`, `POST /api/admin/outages/{id}/resolve`
- `POST /api/admin/announcements`
- `POST /api/owners/{handle}/subscribers`

## Input limits

- Request body: 4 KB for app endpoints, 64 KB for problem reports.
- String fields are capped to match the column widths in `db/migrations/*.sql`. Out-of-range input returns `422 Unprocessable Entity`.
- Handles: lowercase letters, digits, single hyphens; start and end with a letter or digit; max 50 characters.

## SSRF protection (monitor probes)

The probe HTTP client in `Bump.Worker` re-resolves DNS on every connection and rejects any address flagged as private, loopback, link-local, CGNAT, ULA, or multicast (`ProbeAddressGuard`). Auto-redirect is disabled so a 30x to an internal host cannot bypass the guard. URL validation in `MonitorsController` is best-effort because DNS can change between create and probe — the connect-time check is the authoritative barrier.

## Semantic versioning

Bump follows [Semantic Versioning 2.0.0](https://semver.org/). The `version/bumps` endpoint applies the SemVer reset rules atomically: bumping `major` resets `minor` and `patch` to `0`; bumping `minor` resets `patch` to `0`.

## Database conventions

The schema follows these naming conventions: singular tables, every column prefixed with its table's name apart from foreign keys, `pk_`, `fk_`, `ck_`, `ix_` and `ux_` on constraints and indexes, and hand-written migrations named `077_short_description.sql` and recorded in `migration`. The 24 migration files applied before the conventions were adopted keep their hyphenated names.

Three exceptions are deliberate:

- **Integer keys.** Primary keys are `<table>_key`, an integer or bigint, not a `uuid` `<table>_id`. Problem numbers are quoted by people and appear in URLs, and app keys are in the API that build scripts call. Only `account` and `account_session` use a `uuid`, and those are the only keys that end in `_id`. Nothing has read the account tables since sign-in moved to the broker; a later migration drops them.
- **`service_url` width.** It is `character varying(2048)`, not 254, because a probe URL with a query string can run well past 254.
- **`migration` columns.** `filename` and `applied_at` carry no table prefix: the table belongs to the migration runner.

## Hosting

Bump expects to own a hostname, e.g. `https://bump.example.com`. It deploys as two packages on that hostname:

- **`Bump.Web`.** The SPA, a static site at the root. Its `web.config` (`web/public/web.config`) holds the client-route fallback, the `/tenants` and `/bot` redirects, and the cache policy for a Vite build.
- **`Bump.Api`.** An IIS child application at `/api`. Its route templates carry no prefix: IIS strips `/api` as the PathBase, so the API does not know where it is mounted and a release that only changes the SPA does not redeploy it.

An unknown path, or a board for a handle no owner holds, gets the SPA shell with a 200 and the SPA's own not-found page. A static site cannot ask the database whether a handle exists.

Sub-path hosting - mounting all of Bump at `https://example.com/bump/...` - is not supported, and there is no setting for it. Two reasons, in order of importance.

**It puts Bump on a shared origin.** Anything else served from the same hostname is same-origin with Bump, and path does not divide that boundary. An XSS in a neighbouring app can read Bump's DOM and make changes with an operator's session. A subdomain per app keeps each one in its own origin.

**Two assumptions are baked into the build.** `web/vite.config.ts` sets no `base`, so the SPA fetches `/assets/*` from the root, and the session cookie hardcodes `Path = "/"`.

If sub-path hosting ever becomes a requirement, it is deliberate work - a Vite `base` and a cookie path derived from the mount point - not a configuration value.

## Configuration reference

Keys in `config/appsettings.json` / `config/appsettings.work.json`. Each key sits under the process that reads it - `Bump:Api:*` for the API, `Bump:Worker:*` for the worker - and only genuinely shared values stay at the `Bump:` root. Look at the path and you know which host restarts when you change it.

Defaults are not repeated at call sites. Each section binds to a class in `src/Bump.Api/BumpSettings.cs` whose property initializers *are* the defaults, so a value has one home and a section that loses a key during deploy-time substitution cannot silently fall back to a stale literal.

Deploy-time facts, read by both hosts:

| Key                     | Purpose                                                                     |
| :---------------------- | :-------------------------------------------------------------------------- |
| `Release:Environment`   | Deployment label (`work`, `demo`, `test`, `live`). Not `ASPNETCORE_ENVIRONMENT`, which switches behavior. The API refuses to start when empty. |
| `Release:Version`       | Deployed semver, surfaced in the probe user agent and on the About page. Stamped into the published `appsettings.json` by `build/build.ps1`; do not hand-edit. |
| `Serilog:MinimumLevel`  | Log level and per-namespace overrides. Raise a level without cutting a release. |

Shared by the API and the worker:

| Key                              | Purpose                                                                |
| :------------------------------- | :--------------------------------------------------------------------- |
| `Bump:Database:ConnectionString` | Postgres connection string.                                            |
| `Bump:Clip:*`                    | Clip's API address (`BaseUrl`), the key Clip issued to the client `bump` (`ApiKey`), the sending domain Clip granted it (`Domain`), and the From address at that domain (`From`). Optional; an empty `BaseUrl` disables outbound email with a warning at boot, and a `BaseUrl` without the other three stops both hosts. |
| `Bump:Services:*`                | Probe interval, timeout, degraded-latency threshold, history bars, abuse contact, maintenance windows. |
| `Bump:Web:BaseUrl`               | Public status-page URL, embedded in outgoing emails and the probe user agent. Both hosts refuse to start when empty. |

API only:

| Key                                           | Purpose                                                                |
| :-------------------------------------------- | :--------------------------------------------------------------------- |
| `Bump:Api:LogPath`                            | Serilog file directory. Defaults to `tmp/logs/api` when empty.         |
| `Bump:Api:Hosting:Urls`                       | Kestrel listen address. Refuses to start when empty.                   |
| `Bump:Api:Hosting:ClientSecret`               | Bearer key for `POST /api/problems`, and nothing else. Same string every `Bump.Sdk` consumer presents. Refuses to start when empty. |
| `Bump:Api:Problems:ReadSecrets`               | Read-only bearer keys for `GET /api/problems` and `GET /api/problems/{id}`. May be empty; refuses to start on a blank entry or one equal to the reporter key. |
| `Bump:Api:AllowedOrigins`                     | SPA origin allowlist.                                                  |
| `Bump:Api:Security:Apps:ClientSecrets`        | Bearer keys for `/api/apps/**`. Refuses to start when empty.           |
| `Bump:Operators:Allowed`                      | The addresses that may sign in and see everything. An array.           |
| `Bump:Operators:SessionSecret`                | Signs the session cookie. At least 32 characters, and different in each environment. Secret. |
| `Bump:Operators:SessionHours`                 | How long a session lasts. 12 by default.                               |
| `Bump:Operators:HomeUrl`                      | Where the browser lands after signing in. `/dashboard` by default.     |
| `Bump:Operators:DevOperator`                  | Signs this address in without asking. Refuses to start outside `work`. |
| `Bump:Operators:Broker:*`                     | `BaseUrl`, `Company`, `Audience`, `ClientSecret` (secret) and `ReturnUrl`. All five or none; with none and no `DevOperator`, nobody can sign in and the API logs a warning at boot. |
| `Bump:Api:RateLimits:*`                       | `PermitLimit` and `WindowMinutes` per policy: `Apps`, `Problems`, `Auth`, `Subscribe`, `Status`. Both must be greater than zero. |
| `Bump:Api:Subscribers:MaxPerOwner`            | Cap on confirmed subscribers per owner.                                |

Worker only:

| Key                                | Purpose                                                                |
| :--------------------------------- | :--------------------------------------------------------------------- |
| `Bump:Worker:LogPath`              | Serilog file directory. Defaults to `tmp/logs/worker` when empty.      |
| `Bump:Worker:Hosting:Urls`         | Listen address for the worker's `/health` endpoint. Refuses to start when empty. |
| `Bump:Worker:Alerts:PollSeconds`   | Poll cadence; health turns unhealthy after 3× this without a tick.     |
| `Bump:Worker:Alerts:Pushover:AppToken` | Token of the application registered for Bump at pushover.net. Secret. |
| `Bump:Worker:Alerts:Pushover:UserKey`  | Pushover user or delivery-group key that receives outage alerts and problem digests. Secret. |
| `Bump:Worker:Announcements:TickSeconds` | Announcement scheduler tick interval.                             |

## Building release packages

```powershell
pwsh build/build.ps1 -Version 1.2.3
```

The script deploys through Octopus. Copy `build/deployments.example.psd1` outside the repo, fill it in, and pass its path as `-DeploymentsPath`, and the folder that holds the Octopus address and key as `-SecretsPath`.

It:

1. Builds the SPA with `npm ci && npm run build`.
2. Zips `web/dist` as `dist/Bump.Web.<version>.zip`.
3. Publishes `Bump.Api` and `Bump.Worker` in Release mode.
4. Produces one `dist/<project>.<version>.zip` per project.

## Repository layout

```
bump/
├── bump.sln
├── src/
│   ├── Bump.Api/              # Web API + SPA host (packages, problems, auth, monitoring, status)
│   ├── Bump.Sdk/              # Client library for exception reporting
│   └── Bump.Worker/           # Probes, alert digests, announcement scheduler, idempotency sweep
├── tests/
│   └── Bump.Api.Tests/        # xUnit tests for Bump.Api
├── web/                       # React + Vite + Tailwind SPA
├── build/
│   ├── build.ps1              # Builds SPA + publishes dist/<project>.<version>.zip
│   └── deployments.example.psd1 # Shape of the deployments file build.ps1 reads
├── db/
│   ├── migrations/            # SQL migrations (applied automatically on API boot)
│   ├── export-schema.ps1      # Regenerates schema.sql + schema.dot + schema.svg from the live DB
│   ├── schema.sql             # Starting schema (generated)
│   ├── schema.dot             # GraphViz ER diagram (generated)
│   ├── schema.svg             # Rendered ER diagram (generated)
│   ├── seed-canon.sql         # Example rosters: made-up owners, apps and services
│   └── seed-acme-theme.sql    # Example owner theme
├── docs/
│   └── exception-reporting.md # SDK exception-reporting guide
├── tools/                     # Dev-loop scripts (start, stop, reset-database, restore-database)
├── dist/                      # Release artifacts (gitignored)
└── README.md
```

## License

Released under the [MIT License](LICENSE).
