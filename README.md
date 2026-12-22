# Linksy

[![Build and deploy](https://github.com/mxrt0/Linksy/actions/workflows/deploy.yml/badge.svg)](https://github.com/mxrt0/Linksy/actions/workflows/deploy.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A full-stack URL shortener. Sign in, turn long links into short ones with a random or custom code, optionally protect them with a password or an expiry date, and see who clicked: sources, devices and activity over time.

**Live demo:** <https://linksy-f7bra0bsazhafucb.polandcentral-01.azurewebsites.net>
It runs on free Azure tiers, so the first request after a quiet period can take about a minute while the app and database wake up.

![Dashboard](docs/screenshots/dashboard.png)

<details>
<summary>More screenshots</summary>

| Create a link | Analytics |
| --- | --- |
| ![Create link](docs/screenshots/create-link.png) | ![Analytics](docs/screenshots/analytics.png) |

The screenshots are taken from a local instance with sample data.

</details>

## Features

- **Accounts:** registration and sign-in with ASP.NET Core Identity. The session is a JWT in an `HttpOnly`, `Secure` cookie, so scripts in the page can never read it. Each token carries the account's security stamp, so changing or resetting the password, or deleting the account, ends every session on every device.
- **Password reset and email confirmation:** "Forgot password?" emails a single-use link that expires in 2 hours, and the form gives the same answer whether or not the address has an account. New accounts get a confirmation email; signing in doesn't wait for it, and settings shows whether the address is confirmed with a button to resend. Both need an email provider (see [Configuration](#configuration)); without one the site says reset isn't available.
- **Short links:** random 7-character codes from a cryptographic generator, or your own alias with live availability checks and suggestions when it is taken. Aliases are normalised (`My Page` becomes `my-page`) and a few words (`api`, `admin`, ...) are reserved.
- **Expiry and password protection:** links can expire after 1, 7 or 30 days and can require a password. A visitor who enters the right password is remembered on that device for 12 hours; the owner is never asked.
- **Management:** edit the destination or alias, enable or disable, delete, and copy a link or its QR code from the dashboard. Search, filter by status (active, inactive, expired, password protected) and sort by newest, most clicks or alias.
- **Fast redirects:** the visitor is redirected straight away and the click is saved in the background, in batches, by a hosted service. On shutdown it saves whatever is still queued.
- **Analytics:** per link, over 7, 30, 90 or 365 days: clicks per day, unique visitors, traffic sources (Google, X, Discord, QR code, direct, other), the top referring websites, device type, browser and operating system. Scans of the QR code are counted as their own source. Any period can be exported as CSV.
- **Account settings:** display name, default analytics range, password change, and deleting the account. Deleting asks for the password and removes the account, every link and all of their click history at once.
- **Works on a phone:** the dashboard turns into stacked cards and the analytics panels stack below tablet width.
- **Safe by default:** every change to a link and every analytics request is scoped to its owner, passwords are hashed, sign-in gives the same error for an unknown email and a wrong password, and sign-in, registration, link creation and unlocking are rate limited per client address.
- **Privacy-minded analytics:** see [Privacy](#privacy).

## Tech stack

| Layer | Technology |
| --- | --- |
| API | ASP.NET Core Web API on .NET 10, ASP.NET Core Identity, JWT bearer authentication, built-in rate limiting |
| Data | Entity Framework Core 10 with SQL Server, code-first migrations |
| Client | React 19, TypeScript, Vite 8, Tailwind CSS 4, React Router, Recharts |
| Tests | NUnit and Moq, `WebApplicationFactory` with in-memory SQLite, Vitest, Playwright |
| Delivery | GitHub Actions, Azure App Service and Azure SQL |

## Architecture

```mermaid
flowchart LR
    Browser["React SPA"] -->|"/api/*  (JSON + HttpOnly cookie)"| Api
    Visitor["Anyone with a short link"] -->|"GET /r/{code}"| Api
    subgraph Server["ASP.NET Core"]
        Api["Linksy.Api<br/>controllers, auth, rate limits"] --> Services["Linksy.Services<br/>business rules"]
        Services --> Data["Linksy.Data<br/>EF Core, repositories"]
    end
    Data --> SQL[("SQL Server")]
```

- **`Linksy.Api`** only translates HTTP to service calls: routing, authentication, status codes, rate limiting. It also runs the background service that saves queued clicks. In production it serves the built React app too, so the browser talks to a single origin.
- **`Linksy.Services`** holds the rules (alias validation, expiry, password checks, ownership, analytics, account recovery and its emails) and returns `ServiceResult` objects instead of throwing for expected failures.
- **`Linksy.Data`** owns the entities, migrations and repositories. Ownership is enforced inside the repository queries (`WHERE Id = @id AND UserId = @user`), so a forgotten check higher up cannot expose another user's link.
- **`Linksy.Common`** has the small shared pieces: enums, constants, the alias generator, IP anonymisation and the CSV writer.

```
.
├── client/                    React app (Vite)
├── server/
│   ├── src/
│   │   ├── Linksy.Api/        controllers, Program.cs, rate-limit policies, click queue
│   │   ├── Linksy.Services/   business logic, DTOs, results, email senders
│   │   ├── Linksy.Data/       DbContext, entities, migrations, repositories
│   │   └── Linksy.Common/     enums, constants, alias generator
│   └── tests/Linksy.Tests/    unit, data and API integration tests
├── e2e/                       Playwright browser tests
├── docs/screenshots/
└── .github/workflows/         CI and Azure deployment
```

## Run it locally

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 22 (20.19 or newer also works)
- SQL Server: LocalDB (installed with Visual Studio on Windows), SQL Server Express, or any SQL Server you can reach. The default connection string targets LocalDB.

### 1. Trust the development certificate

The session cookie is `Secure`, so the API has to run over HTTPS even on your machine.

```powershell
dotnet dev-certs https --trust
```

### 2. Configure and start the API

Secrets stay out of the repository. Store the JWT signing key (any random string of 32 or more characters) with user secrets:

```powershell
cd server/src/Linksy.Api
dotnet user-secrets set "Jwt:Key" "replace-me-with-a-long-random-string-of-32-plus-chars"
```

Only if you are not using LocalDB, also point the API at your database:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=LinksyDb;Trusted_Connection=True;TrustServerCertificate=True"
```

Then start it. The database and its tables are created by migrations on first start.

```powershell
dotnet run --launch-profile https
```

The API listens on <https://localhost:7196>.

### 3. Start the client

In a second terminal:

```powershell
cd client
Copy-Item .env.example .env
npm ci
npm run dev
```

Open <http://localhost:5173>, create an account and shorten your first link. In development the API allows requests from `http://localhost:5173` (see `appsettings.Development.json`) and the client reads the API address from `VITE_API_URL` in `.env`.

> If the client shows network errors, open <https://localhost:7196/api/auth/me> once in the browser to confirm the certificate is trusted. A `401` response means the API is up.

## Tests

```powershell
dotnet test server/tests/Linksy.Tests
```

```powershell
cd client
npm test
npm run lint
```

Browser tests (Playwright, Chromium). They build the client, start the API against a local database and click through the app:

```powershell
cd e2e
npm install
npx playwright install chromium
npm run e2e
```

They use LocalDB (`LinksyE2E`) by default; set `E2E_CONNECTION_STRING` to use another SQL Server. Emails are written to `e2e/.emails` instead of being sent.

CI runs the server tests, the client tests, ESLint, the client build and the browser tests (against SQL Server in a container) on every push and pull request, and a deploy only goes ahead when they all pass.

What is covered:

| Area | How | Examples |
| --- | --- | --- |
| Business rules | NUnit and Moq against the service layer | alias validation, expiry mapping, password hashing and checks, collision retry, ownership on update, account deletion only with the right password |
| Privacy and export | NUnit | IP anonymisation for IPv4, IPv6 and mapped addresses, keyed visitor ids, CSV quoting and formula neutralising |
| Data layer | EF Core on in-memory SQLite | unique short codes, owner-only toggle and delete, cascading deletes, batched click counts, UTC date handling |
| Background clicks | NUnit | batching, saving what's queued on shutdown, one bad click not losing its batch, a full queue dropping instead of blocking |
| HTTP API | `WebApplicationFactory` running the real pipeline | password reset end to end, single-use reset links, email confirmation, sessions ending after a password change, the real click queue, registration and sign-in cookies, ownership across two users, redirects, password gate, expiry, analytics breakdowns, unique visitors, CSV export, only anonymised addresses stored, health check, rate limiting returning `429`, account deletion removing links and clicks and ending the session |
| Client | Vitest | API client defaults, auth error handling, reset and confirmation requests, short-link URL building, form and API error parsing, account deletion requests, dashboard filtering and sorting, CSV download |

The integration tests give every test client its own forwarded address so the per-client rate limits do not leak between tests. They run on SQLite for speed and isolation, so behaviour that differs from SQL Server, such as case-insensitive collation, is not exercised.

| Browser | Playwright against the real app and SQL Server | sign-up and email confirmation, forgot and reset password (signing out another browser), creating a link and seeing its click in analytics, unlocking a protected link, deleting the account, the dashboard on a 375 px screen |

## API overview

All `/api` routes except registration and sign-in need the session cookie. JSON property names are camelCase.

| Method | Route | Purpose |
| --- | --- | --- |
| `POST` | `/api/auth/register` | Create an account and sign in |
| `POST` | `/api/auth/login` | Sign in |
| `POST` | `/api/auth/logout` | Clear the session |
| `GET` | `/api/auth/me` | Current user, or `401` |
| `GET` | `/api/links` | The caller's links with click counts |
| `POST` | `/api/links` | Create a link |
| `PUT` | `/api/links/{id}` | Edit destination, alias, expiry, password, active flag |
| `PATCH` | `/api/links/{id}` | Toggle active |
| `DELETE` | `/api/links/{id}` | Delete a link and its clicks |
| `GET` | `/api/links/alias/check?alias=` | Availability and suggestions |
| `GET` | `/api/links/alias/preview` | A free random code |
| `GET` | `/api/analytics/{id}?days=30` | Clicks by day, unique visitors, sources, top sites, device, browser and OS |
| `GET` | `/api/analytics/{id}/export?days=30` | The period's clicks as CSV: time, source, referring host, device, browser, OS |
| `GET` `PUT` | `/api/account/profile` | Read or update the profile |
| `PUT` | `/api/account/password` | Change password |
| `POST` | `/api/account/resend-confirmation` | Send a new confirmation email |
| `GET` | `/api/auth/options` | `{ emailEnabled }`: whether reset and confirmation emails can be sent |
| `POST` | `/api/auth/forgot-password` | Email a reset link (body: `{ "email": "..." }`). Same answer for unknown addresses; `503` without an email provider |
| `POST` | `/api/auth/reset-password` | Set a new password with the link's `userId` and `token` |
| `POST` | `/api/auth/confirm-email` | Confirm the address with the link's `userId` and `token` |
| `DELETE` | `/api/account` | Delete the account, its links and clicks (body: `{ "password": "..." }`) |
| `GET` | `/r/{code}` | Redirect to the destination; the click is recorded in the background |
| `POST` | `/r/{code}/unlock` | Submit the password for a protected link |
| `GET` | `/api/health` | `Healthy` (200) or `Unhealthy` (503) after a database check. Also useful as a warm-up ping |

Creating a link:

```http
POST /api/links
Content-Type: application/json

{
  "originalUrl": "https://example.com/some/very/long/path",
  "shortCode": "my-page",
  "password": null,
  "expiry": "7days"
}
```

`shortCode` and `password` are optional. `expiry` is one of `never`, `1day`, `7days` or `30days`. Failures come back as `400` with an `error` reason (`Taken`, `Reserved`, `TooShort`, ...) and, for aliases, `suggestions`.

Rate limits, per client address: 10 requests a minute for sign-in, registration, password changes, reset and confirmation emails and unlocking, 30 for creating and editing links, 120 for everything else.

## Configuration

| Setting | Purpose |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | SQL Server connection string |
| `Jwt:Key` | Signing key, 32 or more characters. Required, never committed |
| `Jwt:Issuer`, `Jwt:Audience`, `Jwt:ExpiryMinutes` | Token settings, defaults in `appsettings.json` |
| `Identity:*` | Password and lockout rules |
| `Cors:AllowedOrigin` | Client origin when it is hosted separately from the API. Leave empty when the API serves the client |
| `Database:ApplyMigrationsOnStartup` | `true` by default |
| `Analytics:VisitorHashKey` | Optional key for visitor ids. When empty, a key is derived from `Jwt:Key` |
| `Database:ConnectTimeoutSeconds` | Seconds to wait for each database connection attempt, 30 by default. Failed attempts are retried up to four times, which covers a paused serverless database waking up |
| `App:PublicUrl` | The site's address, used in links inside emails. Required once an email provider is set (falls back to `Cors:AllowedOrigin`) |
| `Email:ResendApiKey`, `Email:From` | Send email through [Resend](https://resend.com). `From` must be on a domain verified with Resend, e.g. `Linksy <no-reply@mail.example.com>` |
| `Email:PickupDirectory` | Write emails as JSON files to this folder instead of sending them. For local development and the browser tests |
| `RateLimiting:Auth`, `:Write`, `:Standard` | Requests per minute per client address, 10, 30 and 120 by default |
| `VITE_API_URL` (client) | API address. Leave empty to use the same origin |

Environment variables override `appsettings.json`; use double underscores for nesting, for example `ConnectionStrings__DefaultConnection`.

## Privacy

Linksy records what a link owner needs to read their traffic and as little as possible about the visitor:

- **Addresses are anonymised before they are stored.** IPv4 keeps only the first three parts (`203.0.113.57` is stored as `203.0.113.0`) and IPv6 the first 48 bits. The full address never reaches the database.
- **Unique visitors come from a keyed hash.** Each click stores an HMAC-SHA256 of the full address and browser string, cut to 32 hex characters. It tells repeat visits apart without being reversible to an address, and it changes if the key changes.
- **Exports leave addresses and visitor ids out.**
- Clicks recorded before this was added were anonymised by a migration. Their visitor ids use an unkeyed hash, as the key was not available to SQL.

Analytics contain no location data.

You can delete your account from the settings page at any time. It removes the account, its links and every recorded click from the database straight away.

## Deployment

The live demo runs as a single Azure App Service (Linux, .NET 10) backed by Azure SQL. The workflow in [`.github/workflows/deploy.yml`](.github/workflows/deploy.yml) runs the tests, builds the client, publishes the API with the client inside `wwwroot` and deploys it on every push to `main`.

To deploy your own copy:

1. Create an App Service (Linux, .NET 10) and an Azure SQL database.
2. In the App Service configuration set `ConnectionStrings__DefaultConnection` and `Jwt__Key`.
3. Download the App Service publish profile and store it as the GitHub secret `AZURE_WEBAPP_PUBLISH_PROFILE`.
4. Change `app-name` in the workflow to your App Service name and push to `main`.

The API applies migrations when it starts and honours `X-Forwarded-*` headers, so rate limiting sees the real client address behind the Azure front end.

## Known limitations

This is an early version. Things I know it does not do yet:

- The live demo has no email provider connected yet, so reset and confirmation emails are switched off there. Connecting one is configuration only: `Email__ResendApiKey`, `Email__From` and `App__PublicUrl`.
- Clicks wait in memory for up to a second before they are saved. A normal restart saves them, but a crash can lose that last second, and with more than one server each would keep its own queue.
- Analytics have no geographic data, and a public launch would still need a privacy notice.
- Unique visitors are an estimate: two people behind one address with the same browser count once, and one person on two networks counts twice.
- The browser tests run in Chromium only, and there are no component-level UI tests.
- The free tiers mean cold starts and an auto-pausing database.

## License

[MIT](LICENSE)
