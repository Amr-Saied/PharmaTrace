# Progress and decisions

Update this file at the end of every feature. A new Claude Code session reads it to know where we are.

## Now

- **Current milestone:** 1. Login and catalog
- **Status:** milestone 0 is merged and CI is green. No code for milestone 1 yet.
- **Next step:** Amr answers the business questions for milestone 1.

## Who does what

- **Amr** decides business rules, chooses between options, answers review questions and approves. He does not write code.
- **Claude** is the senior engineer and mentor. Claude writes the code and tests, explains in simple English, and says clearly when an idea is bad.

## Decisions made

| Decision | Reason |
| --- | --- |
| Modular monolith, plus one small EDA gateway service | Simple to run; the EDA part depends on a slow outside system |
| .NET 11, Angular 22, pnpm, SQL Server | Amr's tools and skills |
| Web app, not desktop | Companies in different places use the same data |
| Simulated hardware | No cameras or scanners are available |
| CSV files for the EDA, with a mock EDA later | The EDA has no API in Phase 1 |
| Dark, technical, modern and simple design | Amr's choice |
| Opening a pallet is in milestone 7 | The plan covers the full journey |
| Public GitHub repository | Amr's choice. Amr says no contract rule stops this project |
| Services and projects are added only when a milestone needs them | Less memory, and no empty code |
| Own small health checks, not a health check library | The library still uses old driver versions, and each check is only a few lines |
| Keep every branch after its merge | Amr's choice: an old branch is easy to find and compare |
| .NET's own logging: text locally, JSON elsewhere | No extra package is needed before milestone 11 |

## Open questions

Ask each question only when its milestone starts. Give a recommendation each time.

| Question | Needed for | Recommendation |
| --- | --- | --- |
| How do we keep GTIN unique? | Milestone 1 | A unique index on GTIN. Without it, two products can share one GTIN |
| How do we stop the app from changing saved events? | Milestone 1 | Two database users: one for migrations, and a limited one for the app |
| Does Amr approve the three designed screens? | Milestone 4 | Show the pictures and ask |
| Can a closed pallet hold cartons from different batches? | Milestone 4 | Yes; only a carton needs one batch |
| What happens to the cartons when their pallet is opened? | Milestone 7 | They get the pallet's location and can be shipped alone |
| What is the status of cartons after a received pallet is opened? | Milestone 7 | Received, at the pallet's location |
| How does a recalled batch go back to the factory? | Milestone 9 | Allow one special shipment type: return to the factory |
| Can a missing unit be received later? | Milestone 5 | Yes, as a late receive on the same shipment |
| Who can see the full journey of a box? | Milestone 7 | Admin sees all; other companies see only their own steps |
| Is PharmaTrace the final name? | Milestone 13 | Check if the name is already used |

## Review question waiting for an answer

None. Claude explained the milestone 0 answers because Amr asked for them. Ask these again in milestone 1:

1. Why is closing a carton easier in one app than in three microservices?
2. Why does `/health/live` not check RabbitMQ?
3. What must you do after you push a real password?

## Not checked yet

- The `dotnet ef` commands in `CLAUDE.md`. There is no database model before milestone 1.
- The line simulator command. It does not exist before milestone 3.
- The module rule (a module never uses another module's tables) has no test yet, because there are no modules. Add it in milestone 1.
- The exact CSV column layout of the EDA is not known.

## History

| Date | What happened |
| --- | --- |
| 2026-12-16 | Plan, design and starter pack created |
| 2026-12-16 | Milestone 0 built: .NET solution, Docker Compose, health checks, logs, empty Angular app, CI file |
| 2026-12-16 | Milestone 0 merged with green CI (pull request 1) |
