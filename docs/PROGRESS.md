# Progress and decisions

Update this file at the end of every feature. A new Claude Code session reads it to know where we are.

## Now

- **Current milestone:** 0. Setup
- **Status:** not started. Only documents exist.
- **Next step:** answer the open questions for milestone 0.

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

## Open questions

Ask each question only when its milestone starts. Give a recommendation each time.

| Question | Needed for | Recommendation |
| --- | --- | --- |
| Is Docker Desktop installed and running? | Milestone 0 | Check with `docker version` |
| Public or private GitHub repository? | Milestone 0 | Private until Amr checks his contract |
| Does Amr's contract allow this side project? | Before the first push | Amr checks the side-project and ownership rules |
| Does Amr approve the three designed screens? | Milestone 4 | Show the pictures and ask |
| Can a closed pallet hold cartons from different batches? | Milestone 4 | Yes; only a carton needs one batch |
| What happens to the cartons when their pallet is opened? | Milestone 7 | They get the pallet's location and can be shipped alone |
| Can a missing unit be received later? | Milestone 5 | Yes, as a late receive on the same shipment |
| Who can see the full journey of a box? | Milestone 7 | Admin sees all; other companies see only their own steps |
| Is PharmaTrace the final name? | Milestone 13 | Check if the name is already used |

## Review question waiting for an answer

Milestone 0: why one main app, and not many microservices?

## Not checked yet

- The pnpm and Angular commands in `CLAUDE.md` were tested on Linux with Node 22 and pnpm 12.29.0.
- The .NET and Docker commands were **not** tested. Run each one in milestone 0 and correct `CLAUDE.md` if needed.
- The exact CSV column layout of the EDA is not known.

## History

| Date | What happened |
| --- | --- |
| 2026-12-16 | Plan, design and starter pack created |
