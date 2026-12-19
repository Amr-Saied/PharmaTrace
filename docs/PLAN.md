# PharmaTrace implementation plan

This is the product and technical plan. For screens read `docs/DESIGN.md`. For status and open decisions read `docs/PROGRESS.md`.

## Summary

PharmaTrace is a web app that gives every medicine box its own identity and records its journey from the factory to the pharmacy. It is a portfolio project with fake data and simulated hardware.

**Three releases build it step by step.** Release 1 proves one full journey. Release 2 completes the life of a box. Release 3 adds the concepts that real production systems need.

| Release | What it adds | Milestones |
| --- | --- | --- |
| 1. Core journey | Create boxes, pack, ship, receive, CSV export | 0 to 6 |
| 2. Full life of a box | Open cartons, damaged boxes, verify, sell, recall | 7 to 9 |
| 3. Production level | EDA gateway service, monitoring, speed, scaling, deployment | 10 to 13 |
| Not planned | Connection to the real EDA, mobile app, real machines, payments | None |

**How the work is shared:** Claude writes all the code and tests. Amr decides the business rules, chooses between options, answers the review questions and approves each feature before the next one starts.

## Users and main flow

Four roles use the system. Each user belongs to one company and sees only that company's stock and shipments. Only the Admin belongs to no company and sees all of them. The company type decides the role of its users.

| Role | Main job in the system |
| --- | --- |
| Admin | Add companies, locations and users |
| Factory operator | Add products, create batches, pack boxes, send shipments, export files, start a recall |
| Distributor user | Receive shipments, open pallets, send cartons to pharmacies |
| Pharmacy user | Receive shipments, verify boxes, sell them to patients |

The main flow has six steps:

1. The factory operator creates a batch, for example 1,000 boxes of one product.
2. The line simulator asks for serial numbers, then reports each box as good or bad.
3. The operator packs good boxes into cartons, and cartons onto pallets.
4. The factory ships pallets or loose cartons to a distributor.
5. The distributor scans what arrived. The system compares it with what was sent.
6. The distributor ships to a pharmacy, and the pharmacy receives in the same way.

## Business rules

Every important action saves one event, and saved events are never changed or deleted. A mistake is fixed with a new event.

### Identity

- GTIN + serial number is unique forever. A serial is never used again, even for a rejected box.
- Serials are random, not 1, 2, 3, so nobody can guess the next one.
- A serial has 12 random characters, without 0, O, 1, I and L, because people mix them up.
- All serials of a batch are created together when the operator starts production: exactly the planned number. Rejected boxes are not replaced.
- The first camera result of a box stays. The same result again changes nothing. A different result or an unknown serial goes to a problem queue for a person.
- Production is finished when every box of the batch has a result. If the line stops, it continues later with the waiting boxes.
- Only the operator of the factory and the Admin can see serials and DataMatrix codes. Somebody with real serials could print false boxes.
- Every box belongs to exactly one batch. The batch gives it the expiry date.
- Every carton and pallet has one SSCC code.

### Products and batches

- Only the factory operator adds and changes the products and batches of their own factory. The Admin sees them, but cannot change them.
- A GTIN is saved with 14 digits, its last digit is checked, and it is unique.
- The GTIN can change only before the first batch, because later it is printed on boxes. The name can always change.
- A batch has 1 to 100,000 boxes, and it expires after today.
- A batch can change or be cancelled until its production starts. It is never deleted.

### Packing

- A box can be in only one carton. A carton can be on only one pallet.
- All boxes in a carton come from the same batch. This keeps the rules simple.
- A pallet may hold closed cartons of different batches and products, but only from its own location. It has no maximum.
- While a carton is open, the operator can add and remove boxes. Closing it saves the aggregation event.
- A closed carton or pallet changes only when it is opened (disaggregation). Its SSCC code is then never used again.

### Shipping and receiving

- A factory ships to distributors, and a distributor to pharmacies. Every company can also ship between its own locations.
- Only closed cartons and pallets can be shipped. Loose boxes cannot.
- A carton on a pallet cannot be shipped alone. Opening the pallet needs disaggregation.
- A company can ship only what is at its own location now.
- Expired batches cannot be shipped.
- A shipment can change or be cancelled only until it is sent.
- Only the destination company can receive a shipment.
- If something is missing, the shipment is saved as "received with differences". Missing units stay in transit and are marked for investigation. If one arrives later, it is received late on the same shipment.
- A unit that is not in the shipment is refused, and the scan is saved in the report of differences.

**Known limit:** scanning a pallet does not prove that every box is inside. If one box was stolen from a closed carton, only opening the carton and scanning the boxes will show it.

### Allowed status changes

Any change that is not in this table is refused.

| Item | From | Action | To |
| --- | --- | --- | --- |
| Box | Serial reserved | Camera check passes | Commissioned |
| Box | Serial reserved | Camera check fails | Rejected |
| Box | Commissioned | Its carton is closed | Packed |
| Box | Packed | Its carton is opened | Commissioned |
| Box | Commissioned | Pharmacy sells it | Dispensed |
| Box | Commissioned | Damaged, lost or used as a sample | Decommissioned |
| Carton or pallet | Open | Close | Closed |
| Carton or pallet | Closed | Ship | In transit |
| Carton or pallet | In transit | Receive | Received |
| Carton or pallet | Received | Ship again | In transit |
| Carton or pallet | Closed or Received | Open it | Ended |
| Batch | Planned | Change the number, expiry date or quantity | Planned |
| Batch | Planned | Cancel | Cancelled: it stays in the list, and its number is never used again |
| Batch | Planned, not expired | Start production | Active: all its boxes have a serial |
| Batch | Active | Recall | Recalled: no shipping, no sale |

Shipping a pallet changes one row: the pallet. Its cartons and boxes take their place and shipping status from it. This is much faster than updating 1,000 boxes.

## Architecture

The main backend is a modular monolith: one program with eight clear modules, in four Clean Architecture projects (Api, Application, Domain, Infrastructure). One small part, the EDA gateway, is a separate service. It depends on a slow outside system, so its problems must not stop the main app.

```mermaid
flowchart LR
  SIM[Line simulator] -->|gRPC: get serials| APP
  SIM -->|box results| MQ[RabbitMQ]
  MQ <--> APP
  WEB[Angular web app] <-->|REST and SignalR| APP
  subgraph APP[ASP.NET Core app and background workers]
    M1[Identity] ~~~ M2[Catalog] ~~~ M3[Serialization] ~~~ M4[Packing]
    M5[Logistics] ~~~ M6[Pharmacy] ~~~ M7[Recall] ~~~ M8[Reporting]
  end
  APP --> SQL[(SQL Server)]
  APP --> RED[(Redis)]
  APP --> FILES[(File storage)]
  MQ <--> GW[EDA gateway] <--> MOCK[Mock EDA]
```

A module may call another module only through its public interface. It never reads another module's tables directly.

| Part | Choice | Why |
| --- | --- | --- |
| Backend | .NET 11 (SDK 11.0.100), ASP.NET Core, EF Core | Installed on Amr's PC, and [supported for two years](https://devblogs.microsoft.com/dotnet/?p=61205) from November 2026 |
| Frontend | Angular 22 (22.3.1) with pnpm | Users in different places need only a browser |
| Database | SQL Server | Strong transactions and rules |
| Cache and locks | Redis | Fast box checks, and safe work with two app copies |
| Messages | RabbitMQ | The line keeps working if the app is slow |
| Service calls | gRPC | Fast, typed calls from the simulator to the app |
| File storage | Azurite (local Azure Blob Storage) | Large CSV and PDF files stay outside the database |
| Live updates | SignalR | Shows line progress without refreshing |
| Monitoring | OpenTelemetry and Grafana | One place for logs, traces and numbers |
| Tests | xUnit, Testcontainers, Vitest | Backend tests run on a real SQL Server |
| Run and check | Docker Compose, GitHub Actions | One command starts the services, and tests run on every push |

Three patterns protect the data:

- **Outbox:** a message is saved in the same database transaction as the data, then sent. If RabbitMQ is down, nothing is lost.
- **Safe repeat (idempotency):** if the same message arrives twice, the second one changes nothing.
- **Row version:** if two people change the same pallet at the same time, the second person gets a clear error.

## Backend concepts

The project covers 34 backend concepts, and each one solves a real problem in the medicine journey. No single project can teach every concept, so the list ends with what is left out and why.

| Area | Concept | Where it is used | Milestone |
| --- | --- | --- | --- |
| Design | Clean Architecture and modules | The whole backend | 0 |
| Design | Domain model and status rules | Box, carton, pallet, shipment | 4, 5 |
| Design | Domain events | "Carton closed" saves the trace event | 4 |
| Design | CQRS (separate write and read models) | The full history page of a box | 7 |
| API | Validation and standard errors | Every request | 1 |
| API | OpenAPI and versioning | `/api/v1` | 1 |
| API | Paging, filtering and sorting | Product, batch and box lists | 1 |
| API | Idempotency key | Clicking "Receive" twice changes nothing | 5 |
| API | gRPC | The simulator reserves serials | 3 |
| API | Webhooks with a signature | Tell a distributor's system about a recall | 9 |
| Security | JWT and refresh tokens | Login | 1 |
| Security | Roles and policies | Only a factory can start a recall | 1, 9 |
| Security | Multi-tenancy | A company sees only its own data | 1 |
| Security | Rate limiting | Stop someone guessing serial numbers | 8 |
| Security | Audit log and secret handling | Who did what, and no passwords in Git | 1, 13 |
| Data | Indexes and query plans | Find one box among millions | 2, 12 |
| Data | Bulk insert | Save 50,000 serials quickly | 2 |
| Data | Transactions and row version | Two users receive one pallet | 4, 5 |
| Data | Safe database migrations | Change a table without losing data | 1, 13 |
| Data | Streaming large files | Export without filling the memory | 6 |
| Cache | Cache-aside and cache clearing | Fast box check at the pharmacy | 8 |
| Messages | Queue, retry and dead letters | Box results from the line | 3 |
| Messages | Outbox and inbox | No lost or repeated messages | 3, 5 |
| Messages | Saga (long process with steps) | Recall: notify, wait for answers, close | 9 |
| Real time | SignalR | Live line progress | 3 |
| Jobs | Background and scheduled jobs | Create exports, warn about expiry dates | 6, 8 |
| Services | Separate service and contract tests | EDA gateway | 10 |
| Services | Timeout, retry and circuit breaker | The mock EDA is slow or down | 10 |
| Monitoring | Health checks and structured logs | Every service | 0 |
| Monitoring | Traces, metrics and alerts | Follow one box message across services | 11 |
| Scaling | Load testing | Measure the box check under many users | 12 |
| Scaling | Load balancer and two app copies | Run two copies behind YARP | 12 |
| Scaling | Distributed lock | Only one copy runs the nightly job | 12 |
| Delivery | Containers, CI/CD, backup and restore | Online demo | 0, 13 |

### Left out on purpose

| Concept | Why |
| --- | --- |
| Kubernetes | Too heavy for two copies of one app |
| Kafka | RabbitMQ already does this job |
| GraphQL | The screens need simple, known data |
| MongoDB or Elasticsearch | SQL Server finds a box by its code very well |
| Full event sourcing | An append-only event table gives the history with less complexity |
| Many microservices | One separate service is enough to learn the hard parts |

In an interview, explaining why something was not used is as strong as using it.

## Database

The database keeps two things: the status now, for fast screens, and the full list of events, for history. Both are saved in the same transaction, so they always agree.

| Table | Main columns |
| --- | --- |
| Companies | Name, Type (factory, distributor, pharmacy) |
| Locations | CompanyId, GLN (location code), Name |
| Users | CompanyId, Email, PasswordHash, Role, IsActive, MustChangePassword |
| RefreshTokens | UserId, TokenHash, ExpiresAt, RevokedAt |
| Products | ManufacturerId, GTIN, Name, HasBatches, RowVersion |
| Batches | ProductId, BatchNumber, ExpiryDate, PlannedQuantity, Status, RowVersion |
| Boxes | Id (a number), ProductId, BatchId, Serial, Status, CheckedAt (time of the camera result), CartonId (a concurrency token). Later: LocationId (loose boxes only) |
| LogisticUnits | SSCC, Type (carton, pallet), Status, CompanyId, LocationId, BatchId and ProductId (cartons), Capacity, BoxCount, OpenedAt, ClosedAt, ParentId (the pallet of a carton), CartonCount (pallets), ShipmentId (the shipment that holds it now), RowVersion |
| Shipments | Number, FromCompanyId, FromLocationId, ToCompanyId, ToLocationId, Status, PalletCount, CartonCount, CreatedAt, ShippedAt, CancelledAt, ArrivedPalletCount, ArrivedCartonCount, ReceivedAt, RowVersion |
| ShipmentUnits | ShipmentId, UnitId, AddedAt, ArrivedAt, IsActive |
| ShipmentExtras | ShipmentId, SSCC, ScannedAt, UserId (scanned units that are not in the shipment) |
| Notices | Id (the id of its message), CompanyId, ShipmentId, Type, HappenedAt |
| TraceEvents | Type, HappenedAt, SavedAt, LocationId, UserId, Reason |
| TraceEventItems | EventId, BoxId or UnitId, ParentUnitId |
| BoxHistory | BoxId, EventId, Text, HappenedAt (read model) |
| Recalls | BatchId, Status, Reason, StartedAt, ClosedAt |
| RecallTasks | RecallId, CompanyId, Status, AnsweredAt |
| Webhooks | CompanyId, Url, EncryptedSecret |
| ExportFiles | Type, Status, FileName, RowCount, CreatedAt |
| EdaSubmissions | ExportFileId, Status, Attempts, Answer |
| IdempotencyKeys | UserId, Key, Target (what was done), CreatedAt |
| AuditLogs | UserId, Action, Target, HappenedAt |
| OutboxMessages | Queue, Content, CreatedAt, SentAt |
| ProcessedMessages | MessageId, ProcessedAt (only when a message creates no row of its own) |

### Rules the database must enforce

C# checks can fail when two requests arrive together. These rules stay true even then.

| Rule | How |
| --- | --- |
| No duplicate box | Unique index on ProductId + Serial |
| No duplicate carton or pallet code | Unique index on SSCC |
| No duplicate batch for a product | Unique index on ProductId + BatchNumber |
| A box and its batch have the same product | Foreign key on BatchId + ProductId together |
| A pallet is never inside another unit | Check constraint: a pallet has no ParentId |
| A unit is in only one active shipment | Unique index on UnitId where IsActive = 1 |
| A message is handled once | Its id is the primary key of the row that it creates, for example a notice |
| The same click receives once | Primary key on UserId + Key, and Shipments.RowVersion |
| Events are never changed | Triggers refuse every UPDATE and DELETE on TraceEvents and TraceEventItems. Later also a limited database user |
| One box is in one carton | Boxes.CartonId is a concurrency token |
| One carton is on one pallet | LogisticUnits.RowVersion of the carton |

## API and screens

The full system needs eleven screens. Each one uses a small group of API calls under `/api/v1`.

| Screen | What the user does | Main API calls |
| --- | --- | --- |
| Login | Signs in | `POST /auth/login`, `POST /auth/refresh` |
| Admin | Adds companies, locations and users | `POST /companies`, `POST /locations`, `POST /users` |
| Products and batches | Adds a product, then a batch | `POST /products`, `POST /batches` |
| Production line | Starts a batch and watches live progress | `POST /batches/{id}/start`, SignalR |
| Packing | Opens a carton, scans boxes, closes it | `POST /cartons`, `POST /cartons/{id}/scans`, `DELETE /cartons/{id}/boxes/{serial}`, `POST /cartons/{id}/close`, and the same under `/pallets` |
| Shipments | Creates and sends a shipment | `GET /shipments/destinations`, `POST /shipments`, `POST /shipments/{id}/scans`, `DELETE /shipments/{id}/units/{unitId}`, `POST /shipments/{id}/ship`, `POST /shipments/{id}/cancel` |
| Receiving | Scans units and sees differences | `GET /shipments?direction=Incoming`, `POST /shipments/{id}/arrivals`, `POST /shipments/{id}/receive`, `GET /shipments/{id}/extras`, `GET /shipments/notices` |
| Reports | Creates, checks and downloads CSV files | `POST /exports`, `GET /exports/{id}/file`, `POST /exports/check` |
| Box history | Scans one box and sees its full journey | `GET /boxes/{gtin}/{serial}/history` |
| Pharmacy | Verifies a box, then sells it | `GET /boxes/{gtin}/{serial}/status`, `POST /sales` |
| Recall | Starts a recall and follows each company's answer | `POST /recalls`, `GET /recalls/{id}`, `POST /recalls/{id}/answers` |

Every scan field works in two ways: type the code and press Enter, or use the laptop camera.

## Simulated hardware and EDA files

### Hardware

No real machine is needed. Each one has a software replacement.

| Real hardware | Replacement |
| --- | --- |
| Production line and camera | A .NET console app that reports good and bad boxes |
| Handheld scanner | A text field, because many scanners work like a keyboard |
| Mobile scanner | The laptop camera in the browser |
| Label printer | A DataMatrix code on the screen or in a PDF |

The simulator has settings for speed, percentage of bad boxes and duplicate messages. Duplicates are sent on purpose, to test the safe repeat rule.

### EDA files

The Egyptian Drug Authority (EDA) accepts only CSV files in Phase 1, uploaded by hand. These limits come from its [technical FAQ](https://www.edaegypt.gov.eg/media/fs1folht/egyptian-track-trace-for-pharmaceutical-eptts-technical-faq-v3_20262.pdf), version 3:

- One file can have at most 50,000 serial numbers.
- One commissioning file can have at most 5 batches.
- One error rejects the whole file.
- The expiry date inside the DataMatrix uses the format YYMMDD.

PharmaTrace does two things with these rules:

1. **Exporter:** splits the data into files that respect the limits.
2. **File checker:** plays the role of the EDA. It accepts or rejects the whole file, but lists every error so the user can fix them together.

The exporter sits behind one interface, `IRegulatorReporter`. If the EDA publishes an API later, a new class is added and the business code stays the same.

In milestone 10, the EDA gateway sends the same files to a **mock EDA service**. The mock is slow and fails on purpose, to test timeouts and retries. It is an invented API for learning, not a copy of a real EDA system.

**Not known yet:** the exact CSV column layout. Until a public template is found, the project uses its own layout and the README says so.

## Build steps

The work has 14 milestones, in this order. Each one ends with something that runs. Release 1 is already a complete project to show, even if the work stops there.

| Milestone | Claude builds | Amr must be able to explain | Done when |
| --- | --- | --- | --- |
| 0. Setup | Solution, Docker Compose, CI, health checks, logs, empty Angular app | Why a modular monolith and not microservices? | One command starts the services and CI is green |
| 1. Login and catalog | Login, refresh tokens, roles, company data separation, products, batches | How does the app stop company A from seeing company B's data? | A test proves that company A gets nothing from company B |
| 2. Serials and boxes | Random serials, bulk insert, box table, DataMatrix image | Why is a unique index safer than a C# check? | 50,000 serials are saved with no duplicates |
| 3. Line simulator | Simulator, gRPC, RabbitMQ, retry, dead letters, live screen | What happens if the same message arrives twice? | Sending every message twice gives the same result |
| 4. Packing | Cartons, pallets, SSCC codes, domain events, packing screen | What stops one box from entering two cartons? | Two requests together: one succeeds, one is refused |
| 5. Ship and receive | Shipments, outbox, idempotency key, differences report | What happens if RabbitMQ is down when we ship? | Two users cannot receive the same shipment |
| 6. EDA files | Background export, file storage, file checker | Why not create the file inside the web request? | 120,000 boxes create 3 or more valid files |
| 7. Open and decommission | Opening cartons and pallets, damaged boxes, box history page | Why do we have a separate read model? | The history shows every step, in the right order |
| 8. Verify and sell | Box check, sale, Redis cache, rate limit, expiry job | When must we clear the cache? | One box cannot be sold twice, even at the same moment |
| 9. Recall | Recall process, email, signed webhooks | What if one pharmacy never answers? | All known places of the batch are found and its sale is blocked |
| 10. EDA gateway | Separate service, mock EDA, retry, circuit breaker | What does the user see when the EDA is down? | The main app works normally while the mock EDA is off |
| 11. Monitoring | Traces, metrics, dashboard, alerts | How do we find the slow part of one request? | One trace shows a box message across the services |
| 12. Speed and scaling | Load tests, query tuning, two app copies, distributed lock | What breaks when we run two copies? | Before and after numbers are in the README |
| 13. Deployment | Online demo, CD, backup and restore test, final README | How do we go back if a release is bad? | A stranger can use the demo from the README |

### How each milestone works

1. Claude asks questions about the business rules. Amr answers in simple words.
2. Claude shows two options for the important decision. Amr chooses one and says why.
3. Claude writes the code and tests on a feature branch, and runs all checks.
4. Claude explains the result. Amr runs the feature and tries to break it.
5. Claude asks three review questions. Wrong answers are explained again.
6. Amr approves, the branch is merged, and the next feature starts.

Dates are not set. The speed depends on how quickly Amr can review and understand each feature. The rules for branches, checks and commands are in the `CLAUDE.md` file of the repository.

## Tests

The most important tests try to break the business rules, not only check that screens work.

- **Rule tests:** every status change that is not allowed is refused.
- **Database tests:** duplicate serials and double packing fail on a real SQL Server.
- **Same-time tests:** two requests receive the same shipment, and only one succeeds.
- **Failure tests:** RabbitMQ stops during an export, and the message is sent later.
- **Speed test:** save 50,000 boxes and write the measured time in the README.
- **Full journey test:** one batch goes from the factory to the pharmacy.

## Risks

| Risk | What we do |
| --- | --- |
| The project becomes too big | Finish each release before starting the next. New ideas wait until Release 1 is online |
| Amr cannot explain the code | No new milestone until the three review questions are answered |
| EDA rules change | All EDA rules stay inside the Reporting module |
| Readers think it is officially approved | The README says it is a learning project, not a compliant product |

## Sources

- [EDA technical FAQ for Phase 1, version 3](https://www.edaegypt.gov.eg/media/fs1folht/egyptian-track-trace-for-pharmaceutical-eptts-technical-faq-v3_20262.pdf): file limits, codes and reporting format
- [EDA track and trace guideline, 2026](https://www.edaegypt.gov.eg/media/qymmg5az/gl-cip-ppmma-001_en-2026.pdf): who must report each step, including pharmacies
