# PharmaTrace

PharmaTrace gives every medicine box its own identity and follows it from the factory to the pharmacy.

> **This is a learning project, not a compliant product.** It uses invented data, simulated machines and public documents only. No authority has approved it, and it has no connection to the Egyptian Drug Authority.

**Status:** login, companies, locations, users, products, batches, serial numbers and DataMatrix codes and a simulated production line with live progress, and packing boxes into cartons and cartons onto pallets with SSCC codes, and sending and receiving shipments work. CSV export comes next. See [docs/PLAN.md](docs/PLAN.md) for the plan and [docs/PROGRESS.md](docs/PROGRESS.md) for progress.

## Run it

You need Docker, the .NET 11 SDK, Node 26 and pnpm 12.

1. Copy the three settings files. They contain fake values for your own computer.

   ```powershell
   Copy-Item .env.example .env
   Copy-Item src/Api/appsettings.Development.example.json src/Api/appsettings.Development.json
   Copy-Item src/LineSimulator/appsettings.Development.example.json src/LineSimulator/appsettings.Development.json
   ```

2. Start SQL Server, Redis and RabbitMQ.

   ```powershell
   docker compose up -d --wait
   ```

3. Create the database and the first Admin.

   ```powershell
   dotnet tool restore
   dotnet ef database update --project src/Infrastructure --startup-project src/Api
   ```

4. Optional: add invented companies, users, products and batches to try the app. It prints the emails you can sign in with. You can run it again at any time; it adds only what is missing.

   ```powershell
   dotnet run --project src/Api -- demo-data
   ```

5. Start the API.

   ```powershell
   dotnet run --project src/Api
   ```

6. In a second terminal, start the web app.

   ```powershell
   pnpm install
   pnpm --filter client start
   ```

7. Optional, after the demo data: in a third terminal, run the production line. Open batch D001-01 in the web app as `user@nile-pharma.test` and watch the numbers.

   ```powershell
   dotnet run --project src/LineSimulator -- --Batch D001-01 --BoxesPerSecond 10
   ```

   Press Ctrl+C to stop the line. Run it again to continue with the boxes that still wait. Other settings: `--BadPercent`, `--DuplicatePercent`, `--WrongMessages`.

| Address | What you see |
| --- | --- |
| http://localhost:4200 | Web app. Sign in with the `FirstAdmin` values from `appsettings.Development.json` |
| http://localhost:5080/health/ready | State of the three services |
| http://localhost:15672 | RabbitMQ screen (login is in `.env`) |

## Test it

Docker must be running, because the tests start real services.

```powershell
dotnet test
pnpm ng test --watch=false
```
