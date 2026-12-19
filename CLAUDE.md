# CLAUDE.md

Guide for AI coding assistants and humans. Run every command from the **repository root** unless a row says otherwise.

## 1. Overview

PharmaTrace tracks medicine boxes from factory to pharmacy. The backend is a .NET 11 (SDK `11.0.100`, C# 15) ASP.NET Core Web API: a modular monolith in Clean Architecture layers, plus one small EDA gateway service. The frontend is Angular 22 (`22.3.1`), managed with pnpm. SQL Server, Redis, RabbitMQ and the other services run in Docker Compose. It is a portfolio project: **fake data and public documents only**.

**Read before any work:**

- `docs/PROGRESS.md`: current milestone, decisions and open questions. Update it at the end of every feature.
- `docs/PLAN.md`: business rules, architecture, database, API and milestones. Business rules there win over guesses.
- `docs/DESIGN.md`: colors, fonts, screen rules and pictures. Read it before any frontend work.

## 2. Repository Structure

This is the target. A project is created in the milestone that first needs it. Not created yet: `EdaGateway`, `EdaMock`, `Application.Tests`.

```text
.
├── CLAUDE.md
├── docs/                         # PLAN, DESIGN, PROGRESS and design pictures
├── PharmaTrace.slnx              # all .NET projects
├── global.json                   # pins SDK 11.0.100
├── Directory.Build.props         # shared C# settings
├── Directory.Packages.props      # all NuGet versions
├── docker-compose.yml            # external services
├── docker-compose.override.yml   # local ports and dev settings
├── package.json                  # root scripts, packageManager, engines
├── pnpm-workspace.yaml           # workspace + pnpm settings
├── pnpm-lock.yaml                # the only frontend lockfile
├── .env.example                  # copy to .env (gitignored)
├── src/
│   ├── Api/                      # endpoints, auth, SignalR hubs, DI setup
│   ├── Application/              # use cases, DTOs, validators, interfaces
│   ├── Domain/                   # entities, rules, domain events (no packages)
│   ├── Infrastructure/           # EF Core, Redis, RabbitMQ, files
│   ├── EdaGateway/               # separate service that talks to the EDA
│   ├── EdaMock/                  # fake EDA for local use
│   └── LineSimulator/            # fake production line and camera
├── client/                       # Angular app
└── tests/
    ├── Domain.Tests/
    ├── Application.Tests/
    ├── Api.IntegrationTests/     # Testcontainers
    └── Architecture.Tests/       # layer and module rules
```

Each layer uses the same module folders: `Identity`, `Catalog`, `Serialization`, `Packing`, `Logistics`, `Pharmacy`, `Recall`, `Reporting`, and `Tracing` (the append-only trace events that the other modules add).

## 3. Hard Rules (Non-Negotiable)

- **pnpm only.** Never `npm` or `yarn`. First setup: install pnpm 12 (`corepack enable` or `winget install pnpm.pnpm`), then `pnpm install`.
- **One branch per feature.** Never commit or push directly to `main`.
- **External services run in Docker Compose.** Never install a local database, cache or broker.
- **Validate after every code change** (section 7) and report the real output.
- **No secrets in the repo.** Use `.env` and `appsettings.Development.json` (both gitignored). Commit only `.example` versions with fake values.
- **No employer code, documents or data.** Use public specifications and invented data.
- **Trace events are append-only.** Never update or delete one; add a correcting event.

## 4. Common Commands

First setup: copy `.env.example` to `.env`, and `appsettings.Development.example.json` to `appsettings.Development.json` in both `src/Api` and `src/LineSimulator`.

| Task | Command |
|---|---|
| Install frontend packages | `pnpm install` |
| Add a frontend package | `pnpm --filter client add <package>` |
| Start the client (`http://localhost:4200`) | `pnpm --filter client start` |
| Build / test / lint the client | `pnpm ng build` / `pnpm ng test` / `pnpm ng lint` |
| Check / fix client format | `pnpm format:check` / `pnpm format` |
| Generate a component | `pnpm ng g c features/packing/packing-page --type=component` |
| Restore .NET packages and tools | `dotnet restore` then `dotnet tool restore` |
| Build / test the backend | `dotnet build` / `dotnet test` |
| Run the API (`http://localhost:5080`) | `dotnet run --project src/Api` |
| Run the line simulator (the API must run; gRPC is on port 5090) | `dotnet run --project src/LineSimulator` |
| The same, with changed settings | `dotnet run --project src/LineSimulator -- --Batch D001-01 --BadPercent 20` |
| Add a migration | `dotnet ef migrations add <Name> --project src/Infrastructure --startup-project src/Api` |
| Apply migrations and create the first Admin | `dotnet ef database update --project src/Infrastructure --startup-project src/Api` |
| Add demo data (Development only; adds only what is missing) | `dotnet run --project src/Api -- demo-data` |
| Start / stop services | `docker compose up -d --wait` / `docker compose down` |
| Start with explicit files | `docker compose -f docker-compose.yml -f docker-compose.override.yml up -d` |
| Follow logs | `docker compose logs -f sqlserver` |

`pnpm ng` works from the root because the root `package.json` has these scripts:

```json
{
  "packageManager": "pnpm@12.29.0",
  "engines": { "node": "^22.22.3 || ^24.15.0 || >=26.0.0", "pnpm": ">=12", "npm": "use-pnpm", "yarn": "use-pnpm" },
  "scripts": {
    "ng": "pnpm --filter client ng",
    "format": "pnpm --filter client exec prettier --write src",
    "format:check": "pnpm --filter client exec prettier --check src"
  }
}
```

pnpm settings (`engineStrict: true`, `allowBuilds`) live in `pnpm-workspace.yaml`; pnpm 11+ ignores them in `.npmrc`. Keep `engine-strict=true` in `.npmrc` so `npm install` fails. CI also fails if `package-lock.json` or `yarn.lock` exists.

## 5. Docker Compose

Only services with "yes" are in `docker-compose.yml` now. Add each other service in the milestone that needs it.

| Service | Purpose | Host port | Address inside Compose | Added |
|---|---|---|---|---|
| `sqlserver` | Main database | 1433 | `sqlserver:1433` | yes |
| `redis` | Cache, locks, SignalR backplane | 6379 | `redis:6379` | yes |
| `rabbitmq` | Messages (UI on 15672) | 5672, 15672 | `rabbitmq:5672` | yes |
| `azurite` | File storage | 10000 | `azurite:10000` | milestone 6 |
| `mailpit` | Test email (UI on 8025) | 1025, 8025 | `mailpit:1025` | milestone 9 |
| `grafana` | Logs, traces, metrics | 3000, 4317 | `grafana:4317` | milestone 11 |
| `eda-mock` | Fake EDA service | 5180 | `eda-mock:8080` | milestone 10 |

**Which address to use:**

- API in a container → service name: `Server=sqlserver,1433;...`
- API started with `dotnet run` → `127.0.0.1`: `Server=127.0.0.1,1433;...` in `appsettings.Development.json`. Do not use `localhost`: Windows tries IPv6 first, and the SQL driver waits until it times out.
- Browser → never a service name; it cannot resolve one. `environment.ts` uses `apiBaseUrl: '/api'`, and `client/proxy.conf.json` sends `/api` and `/hubs` to `http://localhost:5080`.

Connection settings use `ConnectionStrings:SqlServer`, `ConnectionStrings:Redis` and `ConnectionStrings:RabbitMq`. Compose overrides them with `ConnectionStrings__SqlServer` and so on. Pin image versions and give every service a health check. Integration tests use the same image versions (`tests/Api.IntegrationTests/ApiFixture.cs`); change both together.

The API has two health addresses: `/health/live` (the program runs) and `/health/ready` (all services answer).

## 6. Git Workflow

| Type | Branch | Example |
|---|---|---|
| Feature | `feature/<short-kebab-name>` | `feature/close-carton` |
| Bug fix | `fix/<short-kebab-name>` | `fix/duplicate-scan` |
| Other work | `chore/<short-kebab-name>` | `chore/update-packages` |

1. Start: `git switch main`, `git pull`, `git switch -c feature/<short-kebab-name>`.
2. Commit with Conventional Commits: `feat(packing): close a carton`, `fix(logistics): block double receive`.
3. Open a PR to `main`. Merge only after CI is green and Amr approves. Ask before the first push. Keep every branch after the merge, on GitHub and locally; never delete one.

**PR checklist**

- [ ] One feature only, and the business rule is written in the PR text
- [ ] Validation commands ran, with results in the PR
- [ ] Tests cover the rule and at least one failure case
- [ ] Migration, `docker-compose.yml`, `.env.example` and this file updated if needed
- [ ] No secrets and no real company data

## 7. Validation Matrix (MANDATORY after any code change)

| Area changed | Commands |
|---|---|
| Backend `src/**`, `tests/**` | `dotnet format --verify-no-changes`, `dotnet build`, `dotnet test` |
| Frontend `client/**` | `pnpm install --frozen-lockfile`, `pnpm ng lint`, `pnpm format:check`, `pnpm ng test --watch=false`, `pnpm ng build` |
| Both / shared / API contract | Both rows above |
| Docker files | `docker compose config -q` |
| EF Core model | Backend row + `dotnet ef migrations has-pending-model-changes --project src/Infrastructure --startup-project src/Api` |

**Report the command output. Do not claim success without running it.** If a command fails or cannot run, say so and show the error.

## 8. Coding Conventions — Backend

- `Directory.Build.props`: `net11.0`, `Nullable` enabled, `ImplicitUsings` enabled, `TreatWarningsAsErrors` true, `AnalysisLevel` `latest-recommended`.
- Dependencies point inward: `Api` → `Application` → `Domain`. `Infrastructure` implements `Application` interfaces. `Domain` references no other project.
- A module calls another module only through its public interface or events, never through its tables. `ModuleTests` checks it: add each new table there. Foreign keys between modules are in `PharmaTraceDbContext`.
- Business rules live in `Domain`. Endpoints only map requests to use cases.
- Minimal APIs grouped by module under `/api/v1`. Never return entities; map to DTO records.
- Every endpoint needs a login (fallback policy). Use `AllowAnonymous` only for a public one, and say why in the PR.
- A table with a `CompanyId` needs a query filter in `PharmaTraceDbContext`, so a company sees only its own data. A test fails without it. Use `IgnoreQueryFilters()` only where there is no signed-in user (before login, or in a message consumer), or where a rule lets a user see one small fact of another company (`ShippingPlaces`, `BatchExpiry`, `UnitShipping`), and say why.
- FluentValidation checks input (`ValidationFilter<T>`). Errors use `ProblemDetails`. OpenAPI is on in development.
- Async all the way: pass `CancellationToken`; never use `.Result`, `.Wait()` or `async void`.
- Reads use `AsNoTracking()` and projections. Every list endpoint has paging.
- Use `TimeProvider`, not `DateTime.Now`. Store times in UTC.
- When a feature adds a new kind of data, extend `DemoData` so it can be tried at once.
- Publish messages through the outbox (`IOutbox`), and read them with a `QueueConsumer<T>`. Every consumer must be safe to run twice.
- Log with structured templates. Never log tokens, passwords or connection strings. SignalR sends the access token in the address, so never log query strings.
- A message that can never work goes to a problem queue with the reason. A service that is down is no reason: wait and try again.

## 9. Coding Conventions — Frontend

- Standalone components, `inject()`, `input()` / `output()`, OnPush. No NgModules.
- Control flow: `@if`, `@for` (always with `track`), `@switch`. Never `*ngIf` or `*ngFor`.
- State: signals and `computed()` in feature services. Use RxJS for streams such as SignalR. No NgRx unless Amr approves it.
- Typed reactive forms only. Strict TypeScript and strict templates; no `any`.
- Use the shared parts listed in `docs/DESIGN.md` before writing a new one.
- File names: `packing-page.component.ts`, `packing.service.ts`, `packing.model.ts`. Angular 22 drops `component` by default, so pass `--type=component`.
- Folders: `client/src/app/core`, `shared`, `features/<module>`. Lazy-load every feature route.
- Path aliases: `@core/*`, `@shared/*`, `@features/*`.
- Match `docs/DESIGN.md`: use the `--pt-*` CSS tokens, never hard-coded colors.
- Angular Material gets its colors from the `--mat-sys-*` names in `client/src/styles.css`, which point to our tokens. Add a missing name there.
- ESLint (`angular-eslint`) + Prettier. HTTP calls live in services, not components.

## 10. Testing

| Need | Command |
|---|---|
| One backend test or class | `dotnet test --filter "FullyQualifiedName~CloseCartonTests"` |
| One backend project | `dotnet test tests/Domain.Tests` |
| One frontend file | `pnpm ng test --watch=false --include='**/packing.service.spec.ts'` |

- Backend: xUnit. Integration tests use Testcontainers with real SQL Server, Redis and RabbitMQ. Docker must be running. Never use the EF Core in-memory provider.
- Frontend: Vitest, the Angular 22 default. Match the existing style. Specs sit next to the code.
- Target 90% line coverage in `Domain` and 70% overall. Every business rule needs one allowed case and one refused case.
- Every bug fix starts with a failing test.

## 11. AI Assistant Do / Don't

**Do**

- Create the feature branch first.
- Ask Amr about business rules before coding. Offer two options and recommend one.
- Talk to Amr in simple English. He is not a native speaker.
- Build one small feature at a time, then explain it in simple English.
- Run validation before saying the work is done.
- After each feature, ask three review questions. Wait for the answers and approval before the next one.

**Don't**

- Use `npm` or `yarn`, commit to `main`, or bypass hooks with `--no-verify`.
- Add an external service without updating `docker-compose.yml`, `.env.example` and section 5.
- Delete, skip or weaken a test to make the build pass.
- Edit a migration that is already merged. Add a new one.
- Add a package, pattern or layer without a need in the current feature.

## 12. Troubleshooting

| Problem | Fix |
|---|---|
| `&&` fails in Windows PowerShell 5.1 | Use PowerShell 7, or run the commands one by one |
| `corepack` is missing (not included from Node 25) | Install pnpm with `winget install pnpm.pnpm` |
| `corepack enable` gives a permission error | Run it once in an administrator terminal |
| `ERR_PNPM_IGNORED_BUILDS` | Set each listed package to `true` or `false` under `allowBuilds` in `pnpm-workspace.yaml` |
| `client/` ignores root pnpm settings | Delete `client/pnpm-workspace.yaml` and `packageManager` in `client/package.json`; `ng new` creates both |
| API cannot reach SQL Server, but the container is healthy | Use `127.0.0.1`, not `localhost`, in `appsettings.Development.json` |
| Build error `NU1903` (package with a security problem) | Set a fixed version in `Directory.Packages.props`. Never hide the warning |
| API says `Jwt:SigningKey` is missing, or login fails with "Cannot open database" | Copy the new values from `appsettings.Development.example.json`, then apply the migrations |
| "Failed to load configuration from file" | `appsettings.Development.json` is not valid JSON. Write no notes in it; compare it with the `.example` file |
| Build says a DLL is in use | The API is still running. Stop it with Ctrl+C |
| Port already in use | `docker compose ps`, then change the host port in `docker-compose.override.yml` |
| Old or broken database data | `docker compose down -v`, then `docker compose up -d` (**deletes all local data**) |
| SQL Server container stops | Give Docker at least 2 GB RAM and use a strong `MSSQL_SA_PASSWORD` in `.env` |
| Strange Angular build results | `pnpm ng cache clean` |
| Damaged pnpm store | `pnpm store prune`, then `pnpm install` |
| Wrong .NET SDK | Check `dotnet --list-sdks` against `global.json` |
