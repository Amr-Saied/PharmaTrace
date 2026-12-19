# Progress and decisions

Update this file at the end of every feature. A new Claude Code session reads it to know where we are.

## Now

- **Current milestone:** 5. Ship and receive
- **Status:** milestones 0 to 4 and milestone 5, part 1 (load and send a shipment) are merged (the last one is pull request 11). Part 2 (receiving) is on `feature/receive-shipments`.
- **Next step:** Amr reviews part 2. Then milestone 5 is complete, and milestone 6 (CSV export) starts with questions.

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
| Only the Admin creates users; there is no public sign-up | Amr accepted. The first Admin comes from private settings |
| The Admin belongs to no company | Amr accepted. The Admin manages all companies; every other user has exactly one |
| A user works at all locations of their company | Amr accepted. Simple now, can be limited later |
| A factory operator adds products and batches for their own factory only | Amr accepted |
| A batch can change until its production starts | Amr accepted |
| GTIN is unique in the database | Amr accepted |
| The refresh token is in an HttpOnly cookie; the access token (15 minutes) is in memory | Amr accepted. JavaScript cannot steal a long login |
| A refresh token works once (7 days). If a used one comes back, all logins of that user end | It may be stolen |
| The first Admin is created with the migrations, not by the running API | The running API never needs the Admin password |
| A new user gets a temporary password. The Admin sees it once; the user must change it at first login | Amr accepted. No email service is needed, and the Admin never knows the real password |
| Users and companies are deactivated, never deleted | Amr accepted. The history must keep who did what |
| Normal users see nothing about other companies | Amr accepted. Decide again in milestone 5 |
| The last digit of a GLN is checked, and a GLN is used only once | Amr accepted. It finds typing mistakes |
| The company type decides the role of its users | A factory cannot have a pharmacy user by mistake |
| A database filter in one place separates the companies | A developer cannot forget it in one query |
| After a deactivation, a signed-in user can work for at most 15 minutes | The access token is not checked in the database on every request |
| A wrong batch is changed or cancelled, never deleted | Amr's choice. The history stays complete |
| The GTIN can change only before the first batch | Amr's choice. Later it is printed on real boxes |
| A batch has at most 100,000 boxes | Amr's choice. It finds typing mistakes |
| The Admin sees products and batches, but cannot change them | Amr's choice. It is clear who is responsible |
| A factory page shows its products to the Admin, with a table popup | Amr's choice. The Admin does not need to search in the Products tab. Other companies make no products, so they have no list |
| Demo data is always the same, and only for the Development environment | Amr wanted test data. A problem is easy to repeat, and its known password never reaches a real server |
| Demo cartons and pallets use batches D003-01, D005-01, D006-01 and D027-01 | Batches D001-01, D009-01 and D025-01 still wait for the line simulator |
| All serials are created when production starts, exactly the planned number | Amr's choice. The numbers are ready before the line starts. Rejected boxes are not replaced |
| A serial has 12 random characters without 0, O, 1, I and L | Amr's choice. Nobody can guess the next one, and people do not mix up characters |
| Only the factory and the Admin see serials and codes | Amr's choice. It stops false boxes |
| Boxes have a number as Id and are saved with a bulk insert | The table gets very many rows. 50,000 boxes took about half a second on Amr's computer |
| `@bwip-js/browser` draws the DataMatrix | Amr approved the package. Our own encoder would be more code and more risk |
| The line sends its results through RabbitMQ | Amr accepted. If the app is down, the results wait and nothing is lost |
| The first result of a box stays. The same result again changes nothing | Amr accepted. A slow network can send a message twice |
| A different second result, an unknown serial or an unreadable message goes to the queue `line.box-results.problems` | Amr accepted. A person must look at it. The message keeps the reason |
| No button for "finished": production is finished when no box waits | Amr accepted. If the line stops, it continues with the waiting boxes |
| The operator of the factory and the Admin see the live progress | Amr accepted |
| The state of the box makes repeated messages safe, so there is no table of processed messages yet | Less data. A consumer without such a state needs that table (milestone 5) |
| The live signal has only a batch id. The page then reads the numbers from the API | The access rules stay in one place |
| `Grpc.AspNetCore`, `Grpc.Net.Client`, `Grpc.Tools`, `@microsoft/signalr` | Amr approved the packages. `Google.Protobuf` is needed by the gRPC packages |
| .NET's own logging: text locally, JSON elsewhere | No extra package is needed before milestone 11 |
| Amr approved the packing pictures. The menu shows only screens that exist | Amr's choice |
| Each product has its own carton size (1 to 1,000, demo data uses 50). A carton keeps the size it had when its first box went in | Amr's choice |
| A carton can close before it is full. The screen asks first | Amr's choice |
| The first box decides the batch of a carton. A box of another batch is refused. An empty carton takes any batch again | Amr's choice |
| The operator picks the packing place once. The browser remembers it | Amr's choice |
| The Admin enters a GS1 company prefix (7 to 10 digits) for each factory. Each prefix is used once. Without it, a factory cannot open a carton | Amr's choice |
| A pallet may hold cartons of different batches and different products | Amr's choice |
| A pallet has no maximum number of cartons | Amr's choice. Cartons have different sizes |
| A carton goes onto a pallet only at its own place | Amr's choice. Moving goods between places is a shipment |
| Only a closed carton goes onto a pallet. A carton can come off while the pallet is open | It follows from the packing rules |
| One carton goes onto one pallet, also when two requests come together | The row version of the carton. The second save fails, reads again and answers "on another pallet" |
| The status "Good" means: not in a closed carton yet. There is no extra "not packed yet" number | Amr's choice. The status of each box already shows it |
| A company sends to the next step (factory to distributor, distributor to pharmacy) and between its own locations | Amr's choice. A user sees only the name, place and GLN of companies they can send to |
| A shipment can be cancelled only before it is sent | Amr's choice. After that the truck has left, so the destination must receive it |
| Late arrival: a missing unit can be received later on the same shipment. The shipment stays "received with differences" | Amr's choice. The history stays true |
| A scan of a unit that is not in the shipment is refused and saved in the report of differences | Amr's choice. Accepting it would let in goods that nobody sent |
| A pallet or carton belongs to a shipment from its first scan (`LogisticUnits.ShipmentId`) | Then no other shipment and no pallet can take it. The row version decides between two requests |
| A scan and "Send" at the same moment: the unit is on the truck, or it is refused | Every scan changes the counts of the shipment, so its row version stops one of them |
| Expired batches are checked at the scan and again at "Send" | A batch can expire over night while the shipment waits |
| Units change owner when the destination presses "Finish", not at each scan. A late unit changes owner at once | One moment when the goods are handed over, with one trace event |
| "Finish" needs at least one scanned unit | A truck that never came must stay "in transit" |
| Receiving a pallet changes one row. Its cartons keep the company that packed them, and follow the pallet | The same idea as for sending. `UnitShipping` reads the owner from the pallet |
| "Finish" twice: the browser sends an `Idempotency-Key`. The table keeps the key and what was done, not the old answer | If the answer gets lost, the second try gets the shipment as it is now, and nothing is received twice |
| News for the other company goes through the outbox and RabbitMQ to the table `Notices` | If RabbitMQ is down, the shipment still leaves and the news comes later. The id of the message is the id of the notice, so a second delivery changes nothing and no table `ProcessedMessages` is needed yet |
| All RabbitMQ consumers share the base class `QueueConsumer` | Connect again, try again and the problem queue are written once |
| SSCC: extension digit 0 for a carton and 1 for a pallet, the prefix, the next number of the database sequence `SsccNumbers`, and a check digit | One sequence for all companies, so two requests never get the same number |
| A scan is refused with a reason: unreadable, unknown box, not checked, bad, already in this carton, in another carton, other batch, carton full, carton closed | A refusal is a normal answer (200 with `accepted: false`), not an error |
| The scan field takes the GS1 text of the DataMatrix (with or without the scanner's `]d2` and the separator character) or only a serial | A USB scanner types the code. No phone camera |
| One box goes into one carton, also when two requests come together | `Boxes.CartonId` is a concurrency token and the carton has a row version. The second save fails, reads again and answers "in another carton" |
| "Remove the last box" works for the boxes scanned on the open page | A box keeps no time when it went in, so after a reload the page does not know the last one |
| Closing a carton marks its boxes Packed and saves one trace event, in one transaction | A closed carton cannot change until it is opened (milestone 7) |
| Trace events are protected by database triggers that refuse every UPDATE and DELETE | Amr's choice ("a database rule"). Two database users may come later, before the online demo |
| Trace events live in their own module, `Tracing` | Packing, logistics and recall all add events. None of them owns the tables |

## Open questions

Ask each question only when its milestone starts. Give a recommendation each time.

| Question | Needed for | Recommendation |
| --- | --- | --- |
| Do we also use two database users (one for migrations, a limited one for the app)? | Before the online demo | Yes, together with the triggers |
| What happens to the cartons when their pallet is opened? | Milestone 7 | They get the pallet's location and can be shipped alone |
| What is the status of cartons after a received pallet is opened? | Milestone 7 | Received, at the pallet's location |
| How does a recalled batch go back to the factory? | Milestone 9 | Allow one special shipment type: return to the factory |
| Who can see the full journey of a box? | Milestone 7 | Admin sees all; other companies see only their own steps |
| Is PharmaTrace the final name? | Milestone 13 | Check if the name is already used |

## Review question waiting for an answer

None. Claude explained the milestone 0 answers because Amr asked for them. Ask these again in milestone 1:

1. Why is closing a carton easier in one app than in three microservices?
2. Why does `/health/live` not check RabbitMQ?
3. What must you do after you push a real password?

## Not checked yet

- Messages in `line.box-results.problems` are only visible on the RabbitMQ screen. The app has no page for them.
- Nothing limits how many passwords somebody can try. Add a login limit before the online demo (rate limiting is planned in milestone 8).
- The exact CSV column layout of the EDA is not known.
- The app cannot print a carton or pallet label yet. The screen shows the SSCC number, and the operator can type it.
- The beep of the packing screen was not heard in the automatic browser checks. Listen to it once.

## History

| Date | What happened |
| --- | --- |
| 2026-12-16 | Plan, design and starter pack created |
| 2026-12-16 | Milestone 0 built: .NET solution, Docker Compose, health checks, logs, empty Angular app, CI file |
| 2026-12-16 | Milestone 0 merged with green CI (pull request 1) |
| 2026-12-16 | Milestone 1, feature 1 built: login, refresh tokens, first Admin, login screen |
| 2026-12-17 | Login merged (pull request 3) |
| 2026-12-17 | Milestone 1, feature 2 built: companies, locations, users, separated company data, Admin screens |
| 2026-12-17 | Companies, locations and users merged (pull request 4) |
| 2026-12-17 | Milestone 1, feature 3 built: products, batches, demo data command |
| 2026-12-17 | Products, batches and demo data merged (pull request 5). Milestone 1 is complete |
| 2026-12-17 | Milestone 2 built: serials, boxes, batch page, DataMatrix |
| 2026-12-17 | Amr scanned a DataMatrix with a phone. It was read, and the phone opened GS1 |
| 2026-12-17 | Serials and boxes merged (pull request 6). Milestone 2 is complete |
| 2026-12-17 | Milestone 3 built: line simulator, gRPC, RabbitMQ with a problem queue, live progress. The API was stopped during a run, and no result was lost |
| 2026-12-18 | Line simulator merged (pull request 7). CI on main failed: the SQL Server test container sometimes stops while it starts, and one live signal test read a signal of another test. Both fixed |
| 2026-12-18 | Test fix merged (pull request 8) |
| 2026-12-18 | Milestone 4, part 1 built: GS1 prefix, carton size, cartons with SSCC, packing screen, trace events with triggers. The race test (one box, two cartons at once) passed 5 runs in a row |
| 2026-12-18 | Cartons merged (pull request 9) |
| 2026-12-18 | Milestone 4, part 2 built: pallets, with a scan screen and a list of the cartons on the pallet |
| 2026-12-18 | Demo cartons and pallets in every state. The packing page also lists closed ones |
| 2026-12-18 | Pallets merged (pull request 10). Milestone 4 is complete |
| 2026-12-18 | Milestone 5, part 1 built: shipments with scans, send and cancel, allowed destinations, demo shipments. Two race tests (one carton on two shipments; a scan during "Send") passed 5 runs in a row |
| 2026-12-19 | Sending shipments merged (pull request 11) |
| 2026-12-19 | Milestone 5, part 2 built: receiving with scans, finish with missing units, late arrivals, report of differences, news through the outbox, demo data. Tests cover two users at once, the same click twice, a scan during "Finish", and RabbitMQ that is down |
