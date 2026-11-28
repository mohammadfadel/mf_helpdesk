# HIS Customer Support & Help Desk

Support portal for a company that supplies a Hospital Information System (HIS). Hospital IT staff open incidents and service requests. Company support staff work those tickets, keep internal notes, and track response and resolution targets.

The repository was empty, so this is a new application:

- **API:** ASP.NET Core 9, Entity Framework Core 9, SQL Server
- **Portal:** React 19, TypeScript, Vite, Tailwind CSS 4
- **Auth:** JWT stored in an HttpOnly cookie (`hd_auth`). Passwords are hashed with PBKDF2.
- **Languages:** English and Arabic, with right-to-left layout for Arabic. Strings live in `frontend/src/i18n`.

## Prerequisites

- .NET SDK 9
- Node.js 20 or newer
- SQL Server with a database named `help_desk`
- Windows authentication to that instance (the default connection string), or a SQL login you put in the connection string

The API listens on `http://localhost:5080`. The portal listens on `http://localhost:5173` and proxies `/api` to the API. The browser talks only to the portal origin, so the session cookie stays first-party.

## Run locally

```powershell
dotnet run --project backend/HelpDesk.Api --launch-profile http
```

In a second terminal:

```powershell
cd frontend
npm install
npm run dev
```

Open `http://localhost:5173`.

On startup the API applies EF Core migrations. In Development, `appsettings.Development.json` turns on demo data and a local signing key. The demo password is `HelpDesk!2026`.

## Configuration

Settings come from `appsettings.json`, `appsettings.Development.json`, and environment variables. Do not put production secrets in source control.

| Setting | Purpose |
| --- | --- |
| `ConnectionStrings:HelpDesk` | SQL Server connection. Default uses Windows auth against `localhost` / `help_desk`. |
| `Jwt:SigningKey` | HMAC key, at least 32 characters. A `DEV_ONLY` key is refused outside Development. |
| `Jwt:ExpiresMinutes` | Session length. Default 480. |
| `Seed:DemoData` | `true` only for a local demo. Production leaves this `false`. |
| `Seed:Password` | Shared password for seeded demo accounts. |
| `Smtp:Host` and `Smtp:From` | Both must be set before any email is sent. Otherwise only in-app notifications run. |
| `Smtp:Port`, `Smtp:User`, `Smtp:Password`, `Smtp:EnableSsl` | Optional SMTP credentials. They stay on the server. |
| `Storage:AttachmentsPath` | Folder for uploads. Default is `storage/attachments` under the API project. |
| `Cors:Origins` | Browser origins allowed to call the API with credentials. |

Environment variable form uses `__`, for example `ConnectionStrings__HelpDesk` and `Jwt__SigningKey`.

Portal settings that administrators can change in the app (reopen window, attachment size, SLA warning, retention) are stored in the `AppSettings` table, not in these files.

## Demo accounts

All of them use `HelpDesk!2026`.

| Email | Role | Organization |
| --- | --- | --- |
| `noura.ali@cityhospital.local` | Hospital IT user (Arabic) | City General Hospital (`CGH`) |
| `it.admin@cityhospital.local` | Hospital IT administrator | City General Hospital |
| `khaled.omar@alkhaleej.local` | Hospital IT user (Arabic) | Al Khaleej Clinic (`AKC`) |
| `it.admin@alkhaleej.local` | Hospital IT administrator | Al Khaleej Clinic |
| `layla.hassan@hissupport.local` | Support agent | Company |
| `omar.saleh@hissupport.local` | Support agent (Arabic) | Company |
| `manager@hissupport.local` | Support manager | Company |
| `admin@hissupport.local` | System administrator | Company |

Seeded organizations also include Noor Medical Center and Al Amal Dispensary.

## How access works

- A hospital user only receives tickets, attachments, users, and reports for their own organization. Another organization's id returns 404.
- Hospital IT users see every ticket in the organization when visibility is "all members". Otherwise they see tickets they opened or follow.
- Hospital administrators see every ticket in their organization and can add users there.
- Support agents see the unassigned queue, their team's unassigned tickets, and tickets assigned to them. They cannot work a teammate's ticket.
- Support managers and system administrators can see and reassign tickets across the company.
- Internal notes and their attachments are omitted from every hospital response, including the ticket API and file download.

Permissions are checked on the API. Hiding a button is not the authorization check.

## Tickets and service levels

References look like `HIS-2026-000123`.

Statuses: New, Open, In Progress, Waiting for Customer, Escalated, Resolved, Closed, Reopened. The API rejects transitions that are not allowed for that role.

The first public reply from the company records the first response. An internal note does not. While a ticket is Waiting for Customer, the SLA clock pauses and the deadlines move forward by the wait.

Demonstration targets, stored as SLA policies and editable by a manager:

| Priority | First response | Resolution | Clock |
| --- | --- | --- | --- |
| Critical | 15 minutes | 4 hours | Calendar time |
| High | 1 hour | 8 hours | Business hours |
| Medium | 4 hours | 24 hours | Business hours |
| Low | 8 hours | 40 hours | Business hours |

The default business calendar is Asia/Riyadh, Sunday–Thursday, 08:00–17:00. Times are stored in UTC and shown in the organization time zone.

These targets are portal configuration, not a contractual commitment.

## Attachments

Allowed types: png, jpg, jpeg, gif, webp, pdf, txt, log, csv, json, xml, zip. The API checks the file signature, not only the extension. The default limit is 10 MB (configurable from 1 to 25 MB).

Do not upload patient-identifiable information, passwords, or access tokens. The ticket form states that warning.

## Notifications and email

Ticket create, assign, reply, status, priority, escalation, SLA warning, SLA breach, resolve, and reopen create an in-app notification. Duplicate events are suppressed with a dedup key.

Email is sent only when SMTP host and from-address are configured. Message bodies are not copied into the email or the audit log.

## Tests

```powershell
dotnet test backend/HelpDesk.Api.Tests
```

The tests cover status transitions, tenant visibility, ticket references, business-hour SLA math, password rules, and attachment signatures.

```powershell
cd frontend
npm run build
```

## Project layout

```
backend/HelpDesk.Api          API, EF Core model, migrations, seed
backend/HelpDesk.Api.Tests    Domain rule tests
frontend/src                   Portal pages, API client, English and Arabic strings
```

Swagger is available in Development at `http://localhost:5080/swagger`.
