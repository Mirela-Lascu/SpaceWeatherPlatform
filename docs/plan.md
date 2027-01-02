# Plan: Space weather early warning and notification platform (SOA, .NET 10)

## Progress

Last updated: 2027-01-02

| Step | Status |
|---|---|
| Dec 30: ADR-0001, skeleton, compose, CI, architecture tests | **Done**, CI is green |
| Dec 31: event schemas, Contracts, Messaging | **Done** on Jan 1, CI is green. ADR-0002, 0003, 0005 and 0006 written |
| Jan 2–3: Observation | **Done** on Jan 2, CI is green. Real NOAA data is in the database |
| Jan 4–5: Assessment | **Done** on Jan 2, tests pass locally. A drill creates exactly one `WarningIssued`. ADR-0004 written |
| Jan 6: Subscription | **Next**, not started |
| Jan 8–9: Notification | To do |
| Jan 10–11: Portal and dashboard | To do |
| Jan 12: measure QA-1 and QA-2 | To do |
| Jan 13: README, diagrams, remaining ADRs, feature freeze | To do |
| Jan 14: buffer and demo rehearsal | To do |
| Jan 15: final check, tag `v1.0` | To do |

**Schedule:** three days ahead. January 7 is still a free buffer day.

**Notes for the next steps:**
- A service uses the library with `AddMessaging<TDbContext>(configuration.GetSection("RabbitMq"))` and `AddMessagingTables()` in its `DbContext`. A service that reads events also calls `AddMessageConsumer("queue-name", ...)`.
- The replay logic is in `DeadLetterReplayer`. Assessment has its admin endpoint, and Notification needs the same one (`AdminKeyFilter` checks the key).
- The outbox is checked every second, so set the log level of `Microsoft.EntityFrameworkCore.Database.Command` to `Warning` in each service.
- Do not turn on EF Core's `EnableRetryOnFailure`: it does not work with the consumer's own transaction. The retry queue does this job.
- Observation is at `http://localhost:8081/api/observations/` when the platform runs. The C# response types for its callers are in `SpaceWeather.Contracts/Rest`.
- Assessment is at `http://localhost:8083/api/` when the platform runs. Port 8082 is used by another program on the development computer, so the next services take 8084 and 8085.
- The admin endpoints need the header `X-Admin-Key` with `ADMIN_KEY` from `.env`. An `.env` file made before January 2 needs this new line.
- Known limit: a cancelled NOAA warning (`K05W` without `validUntil`) is ignored, but it does not withdraw the original warning, which counts until its own end.
- Until Notification exists, the `WarningIssued` events wait in Assessment's outbox and the log says so. This is expected. They are older than their `validUntil` when Notification starts, so it must mark them `Expired`.
- To add a service to Docker Compose, copy the `observation` block: `deploy/Service.Dockerfile` builds any service.
- To change a table: `dotnet ef migrations add <Name> --project src/Services/Observation/Observation.Api -o Persistence/Migrations`. The service applies it when it starts.

## Context

This is the ASS seminar project. The topic and SOA are approved. One student builds it, and it must be complete by **January 15**, so the design stays as simple as the requirements allow.

**The problem.** Geomagnetic storms disturb power grids, GPS and radio. NOAA publishes the data, but people must watch it themselves. The platform collects the data, decides when a storm is happening or likely, and warns subscribers by Telegram and email.

**Scope:** local run with Docker Compose (no cloud deployment), Telegram and email, one polished dashboard page without login (Chart.js, 1–2 days, built after the backend).

## 1. The four services

| Service | Responsibility | Data it owns (own database) |
|---|---|---|
| **Observation** | Polls NOAA, validates and stores measurements, serves them to others | Kp values, Kp forecast, solar wind, NOAA alerts |
| **Assessment** | Applies the storm rules and the prediction, decides whether to issue a warning | Assessments, warnings (level, reason, validity) |
| **Subscription** | Registers, confirms and removes subscribers; answers "who wants this warning?" | Subscribers, channel, address, minimum storm level |
| **Notification** | Writes and sends the messages, retries failures | Deliveries (status, attempts, sent time) |

The **Portal** is not a fifth service. It is a consumer: it serves the dashboard and forwards browser calls to the services (YARP reverse proxy). It has no business logic and no database.

PostgreSQL runs as one server with four databases and four users. Each user can open only its own database, so a service *cannot* read another one's tables (REQ-03).

### Storm rules (in Assessment)

| Rule | Condition | Result |
|---|---|---|
| Observed Kp | Observed or estimated Kp is at storm level | Alert: storm now |
| Predicted Kp | Prediction reaches storm level in the next 24 h | Watch: storm likely |
| Solar wind | 15-minute average: Bz ≤ −10 nT and speed ≥ 500 km/s | Warning: storm possible within the hour |
| NOAA warning | NOAA issued a K-index warning of 5 or more (`K05W`, `K06W`, …) | Warning: official source |

**How long each finding is valid:**
- Estimated Kp: until its 3-hour period ends. Observed Kp: one period longer, because NOAA publishes it only after its period ends.
- Predicted Kp: until the predicted period ends. If several periods reach storm level, the strongest one counts.
- Solar wind: one hour after the newest measurement, the time the wind needs to reach the Earth.
- NOAA warning: until the end that NOAA gives.

**The solar wind limits** are in configuration. Source for the report: Gonzalez and Tsurutani (1987), *Criteria of interplanetary parameters causing intense magnetic storms (Dst < −100 nT)*, Planetary and Space Science 35(9), 1101–1109, [doi:10.1016/0032-0633(87)90015-8](https://doi.org/10.1016/0032-0633(87)90015-8). They found Bz below −10 nT and an electric field above 5 mV/m, which is 10 nT at 500 km/s, for more than 3 hours before intense storms. We use 15 minutes because waiting 3 hours would be too late for a warning. The price is more false warnings. The rule always gives G1: the wind says that a storm is possible, not how strong it will be. At least 10 of the 15 minutes must be measured.

A warning is issued only when it is news: the level rises, it is more urgent (watch → warning → alert), or the previous warning has expired. Otherwise every poll would send the same message again. The urgency matters because a storm that was announced as "G1 likely" must still cause a message when it really starts as G1.

**Drills are tracked separately.** `WarningPolicy` keeps two independent tracks, real and drill, and compares a warning only with earlier ones of the same track. Without this, a G5 drill would silence a real G2 storm that follows it. Drills also never change the current storm level on the dashboard; they appear in the list with a DRILL label.

**Every warning has a `validUntil` time.** It is calculated from the time of the data, not from the time of processing, so old data cannot create a fresh-looking warning.

### Facts from the sample files that affect the code

- **G1 starts at Kp 4.67, not 5.** The samples show 4.67 → `G1` and 5.67 → `G2`. A simple `Kp >= 5` check would miss storms. At the other end, 8.67 is still G4 and only 9 is G5 ([NOAA scales](https://www.swpc.noaa.gov/noaa-scales-explanation)).
- The field is `Kp` in one file and `kp` in the other.
- Times have no time zone. The alert texts say UTC, so all times are read as UTC. Alerts use a different date format.
- Solar wind has three spacecraft per minute, and only one is `active`. Wind can be a minute behind the magnetic data, and one spacecraft stamps it 10 seconds into the minute, so join them by minute.
- The two solar wind files total about 4 MB per download, or 0.3 MB with compression. Poll them every 2 minutes with compression, and the other files every 5 minutes.

## 2. Communication

```
NOAA SWPC --HTTPS--> Observation --ObservationsRecorded--> Assessment --WarningIssued--> Notification --> Telegram
                          ^                                    |                            |  |          SMTP email
                          +------- REST: read measurements ----+                            |  |
                                                                                            |  |
Browser --> Portal --REST--> Observation, Assessment, Subscription                          |  |
                                 Subscription <------- REST: matching subscribers ----------+  |
                                 Subscription --SubscriptionRequested--------------------------+
```

**RabbitMQ: "something happened"** (one topic exchange, durable queues)

| Event | From → to | Why asynchronous |
|---|---|---|
| `ObservationsRecorded` | Observation → Assessment | Collecting data must not wait for analysis |
| `WarningIssued` | Assessment → Notification | A warning must survive if Notification is down |
| `SubscriptionRequested` | Subscription → Notification | Sends the confirmation email |

**REST: "I need an answer now"**

| Call | Purpose |
|---|---|
| Assessment → Observation `GET /api/observations/...` | The event only says "new data"; the measurements are too large for a message |
| Notification → Subscription `GET /internal/subscribers?minLevel=` | Subscriber data stays with its owner |
| Portal → services | Dashboard data, subscribe, confirm, unsubscribe |

The Portal does not forward `/internal/*`, so subscriber addresses never reach the browser.

**Contracts come first, and do not depend on C#.** The `contracts/` folder is the source of truth:

- `contracts/openapi/*.yaml`: one OpenAPI document per service.
- `contracts/events/*.schema.json`: one JSON Schema per event, plus one for the common envelope: `messageId`, `type`, `version`, `occurredAt`, `data`.
- `contracts/README.md`: exchange name, routing keys and the rules below.

Rules: camelCase names, UTC times ending in `Z`, enums as text, and no .NET type names in messages. Adding an optional field is allowed; a breaking change needs a new version.

`SpaceWeather.Contracts` only implements these files in C#. Contract tests keep both sides equal: C# events must validate against the schemas, and each running service must offer the documented paths and return responses that match its OpenAPI document. A Python service can therefore read Observation's data or consume events using only `contracts/`. The contract for *calling* the Python model is written when that model is built, not now.

**External services, all real:** NOAA SWPC (HTTPS/JSON), Telegram Bot API, SMTP email. An empty Telegram or SMTP setting disables that channel with a clear log message, so anyone can start the project without these accounts.

**No lost messages**
1. **Outbox:** the data and its event are saved in one database transaction; a worker then publishes the event. If RabbitMQ is down, the event waits.
2. **Idempotent consumer:** processed message IDs are stored, so a repeated message changes nothing.
3. **Retry queue:** a failed message returns after 30 s. After 40 attempts (20 minutes) it goes to a dead-letter queue.
4. **Unique delivery:** one row per warning and subscriber. A worker sends pending rows and retries them until the warning expires. Permanent errors, such as a blocked bot, are marked `Failed` at once.
5. **Resending dead letters:** `POST /api/admin/{service}/dead-letters/replay` (admin key) on Assessment and Notification moves the messages waiting in that service's dead-letter queue back to its main queue and returns the count. Message IDs stay the same, so nothing is processed twice. It handles only the messages present at the start, so a broken message cannot loop forever.

**An expired warning is never sent.** Notification checks `validUntil` twice: when it receives the event, and again just before each send. An expired delivery gets the status `Expired` and stays visible in the database. This also makes replaying old dead letters safe. Confirmation emails follow the same rule with the expiry of their code (24 h).

**Subscribing.** A Telegram bot cannot write first to a person. The form therefore returns a bot link with a one-time code; pressing Start confirms the subscription. Email uses the same code in a confirmation link. This also stops people from subscribing someone else.

**Links in emails** start with `PUBLIC_BASE_URL` from `.env` (default `http://localhost:8080`), for both confirming and unsubscribing. Notification checks at startup that it is a valid http or https address and stops with a clear message if not. The default link opens only on the computer running the platform; to open it on a phone, set the computer's network address. The link opens a small Portal page with a Confirm button, because some mail programs open links automatically.

**Demo without a storm.** The Sun may be quiet during a demonstration. `POST /api/admin/drills`, protected by an admin key, takes a Kp and a validity (15 minutes by default). It runs through the drill track of `WarningPolicy` and sends real messages marked **DRILL**. A second drill of the same level is skipped until the first expires, so use a short validity or a higher level when rehearsing. Real warning systems run drills too.

**Prediction.** `IStormPredictor` has one implementation now, `NoaaForecastPredictor`, which uses NOAA's own forecast. A Python model would later be a second implementation; no other service would change.

## 3. Why this is SOA and not microservices

| | Microservices | This project (SOA) |
|---|---|---|
| Service size | Small, often one per bounded context | Four broad business capabilities |
| Contracts | Each service defines its own | One common, technology-neutral set (`contracts/`), governed centrally |
| Messaging | Each team chooses | One shared broker, one event format, one messaging library |
| Infrastructure | Each service has its own | Shared PostgreSQL server and broker |
| Release | Independently | One platform, released together with one compose file |
| Main goal | Independent teams and deployment | Reusing services across consumers |

**Reuse example:** Observation serves both Assessment and the dashboard, and could later serve the Python model.

**The two styles overlap.** Separate databases are a practice common in microservices, used here because REQ-03 asks for data ownership. The common formal contracts, shared infrastructure and joint release are what make it SOA. Published contracts are also a classic SOA principle: a consumer needs the contract, not the code. There is no heavy enterprise service bus: RabbitMQ only carries messages, and the logic stays in the services.

## 4. Quality-attribute scenarios

**QA-1: Performance (timely warning)**

| | |
|---|---|
| Source | Observation service |
| Stimulus | Stores new data that shows a storm of G1 or higher |
| Artifact | Assessment, Subscription, Notification, RabbitMQ |
| Environment | Normal operation, 100 confirmed subscribers |
| Response | A warning is issued and handed to the channel for every matching subscriber |
| **Measure** | **95% of messages handed over within 60 s of the data being stored; 100% within 2 min** |

*Answered by:* events instead of scheduled checks between services, and parallel sending in Notification. The polling delay (at most 2 or 5 min) is reported separately.

**QA-2: Reliability (a service fails during a storm)**

| | |
|---|---|
| Source | Infrastructure fault |
| Stimulus | Notification is down for 10 minutes while 5 warnings are issued |
| Artifact | Notification, RabbitMQ, outbox |
| Environment | Storm in progress |
| Response | Observation and Assessment continue; warnings wait in the queue; after the restart the valid ones are sent and the expired ones are marked `Expired` |
| **Measure** | **0 valid warnings lost; all sent within 2 min of restart; exactly 1 delivery row per warning and subscriber; 0 expired warnings sent** |

*Answered by:* durable queues, outbox, idempotent consumers, expiry check before sending. *Known limit:* a crash between sending and saving "sent" can repeat one message. For warnings, a repeat is better than a loss.

Both are measured on January 12, and the real numbers go in the report. Load tests use a fake channel so that nobody receives 100 messages; the demo uses the real ones.

## 5. Architecture decisions

- [ADR-0001: why SOA](adr/0001-choice-of-architecture.md)
- [ADR-0002: one PostgreSQL server, a database per service](adr/0002-database-per-service.md)
- [ADR-0003: messaging](adr/0003-messaging.md)
- [ADR-0004: prediction behind an interface](adr/0004-prediction-behind-an-interface.md)
- [ADR-0005: language-neutral contracts](adr/0005-language-neutral-contracts.md)
- [ADR-0006: Core and Api projects](adr/0006-core-and-api-projects.md)

## 6. Folder structure

```
SpaceWeatherPlatform/
├── README.md, .env.example, docker-compose.yml, SpaceWeatherPlatform.slnx
├── .github/workflows/ci.yml
├── docs/adr/, docs/diagrams/          # modules, components and connectors, allocation
├── contracts/                         # source of truth: openapi/, events/, README.md
├── src/
│   ├── Shared/
│   │   ├── SpaceWeather.Contracts/    # C# implementation of contracts/, no logic
│   │   └── SpaceWeather.Messaging/    # RabbitMQ, outbox, idempotency
│   ├── Services/
│   │   ├── Observation/   Observation.Core/   Observation.Api/
│   │   ├── Assessment/    Assessment.Core/    Assessment.Api/
│   │   ├── Subscription/  Subscription.Core/  Subscription.Api/
│   │   └── Notification/  Notification.Core/  Notification.Api/
│   └── Portal/SpaceWeather.Portal/    # YARP + wwwroot dashboard
└── tests/
    ├── Observation.Tests/ (Fixtures/) … one project per service
    ├── Architecture.Tests/            # NetArchTest
    ├── Contract.Tests/                # C# and services against contracts/
    └── Integration.Tests/             # real PostgreSQL and RabbitMQ (Testcontainers)
```

**Two projects per service, one rule:** `Api → Core`, never the reverse.
- **Core:** domain, use cases and interfaces. No EF Core, ASP.NET or RabbitMQ.
- **Api:** controllers, database, HTTP clients, workers.

The compiler enforces this because Core has no reference to those libraries. NetArchTest also checks that services do not reference each other and that controllers do not use a `DbContext`.

**Git note:** `.gitignore` excludes `samples/` and `docs/requirements.pdf`. The trimmed copies therefore go in `tests/.../Fixtures/`; a folder named `samples` would be ignored anywhere in the repository.

## 7. Classes (44; DTOs, enums, interfaces and controllers not counted)

| Where | Classes |
|---|---|
| **Observation** (10) | `KpReading`, `KpForecastEntry`, `SolarWindSample`, `NoaaAlert`, `KpParser`, `SolarWindParser` (active only, joins by time), `NoaaAlertParser`, `NoaaSwpcClient`, `ObservationIngestionService`, `NoaaPollingWorker` |
| **Assessment** (13) | `GeomagneticScale` (Kp → G level), `StormWarning`, `StormAssessment`, `ObservedKpRule`, `PredictedKpRule`, `SolarWindRule`, `NoaaWarningRule`, `StormAssessor` (combines the rules), `AssessmentService` (new data → rules → warning), `WarningPolicy` (prevents repeats, separate real and drill tracks), `NoaaForecastPredictor`, `ObservationApiClient`, `DrillService` |
| **Subscription** (5) | `Subscriber`, `ConfirmationToken`, `SubscriptionManager`, `SubscriberMatcher`, `TelegramLinkWorker` |
| **Notification** (7) | `Delivery`, `RetryPolicy`, `MessageComposer`, `TelegramChannel`, `EmailChannel`, `DeliveryWorker`, `SubscriptionApiClient` |
| **Messaging** (9) | `RabbitMqConnection`, `ServiceQueues`, `RabbitMqPublisher`, `RabbitMqConsumer`, `MessageHandlers`, `OutboxMessage`, `OutboxPublisher`, `ProcessedMessage`, `DeadLetterReplayer` |

Main interfaces: `IStormPredictor`, `IStormRule`, `INotificationChannel`, `INoaaClient`, and one repository interface per service. Rules and channels use the Strategy pattern: a new rule or channel is a new class, not a change to existing ones.

**Libraries:** EF Core with Npgsql, RabbitMQ.Client, MailKit, YARP, Microsoft.Extensions.Http.Resilience, xUnit, NetArchTest, Testcontainers, and a JSON Schema validator for the tests. Check .NET 10 support and the licence when adding each one.

## 8. Build order

Write each service's OpenAPI document first, on the first day of that service. Commit at every working step. Write the report alongside the code, not at the end.

| Date | Work | Done when |
|---|---|---|
| **Wed Dec 30** | ADR-0001, solution skeleton, compose with PostgreSQL and RabbitMQ, CI, architecture tests | CI is green |
| **Thu Dec 31** | Event schemas, Contracts, Messaging (outbox, consumer, retry and dead-letter queues, replay) | A test event survives a RabbitMQ restart; a dead letter can be replayed |
| Fri Jan 1 | Free | |
| **Jan 2–3** | Observation: fixtures, parsers, polling, REST · *report ch. 1* | Real NOAA data in the database |
| **Jan 4–5** | Assessment: rules, policy with two tracks, predictor, drill · *report ch. 2* | A drill creates one `WarningIssued` |
| **Wed Jan 6** | Subscription: register, confirm, match · *report ch. 3* | Email and Telegram subscribers can be stored |
| Thu Jan 7 | Buffer | |
| **Jan 8–9** | Notification: Telegram, email, retries, expiry · *report ch. 4* | **Milestone: drill → message on a phone** |
| **Jan 10–11** | Portal and dashboard | Page refreshes by itself with live data |
| **Tue Jan 12** | Measure QA-1 and QA-2, fix problems | Real numbers recorded |
| **Wed Jan 13** | README, three diagrams, remaining ADRs · *report ch. 5* · **feature freeze** | A fresh clone runs by following only the README |
| **Thu Jan 14** | Buffer, demo rehearsal, *report ch. 6* | Full demo done twice |
| **Fri Jan 15** | Final check against the PDF checklist, tag `v1.0`, push | CI green before the deadline |

After January 15: final report and slides.

**Dashboard (Jan 10–11):** current Kp with storm-level colours, Kp history and forecast chart, solar wind charts (Bz and speed), latest warnings, subscribe form. Plain HTML and JavaScript, refreshed every 60 s. Chart.js is stored in the repository, so the page does not depend on a CDN.

**Optional parts, removed first if time is short:** (1) `NoaaWarningRule`, (2) the solar wind charts, (3) one integration test. The outbox, idempotency, expiry check, architecture tests, CI and README are essential and stay.

**Accounts needed:** a Telegram bot token from @BotFather and an SMTP account, both by January 6. Keep them only in `.env`, which git already ignores.

## 9. Verification

- `dotnet test` runs everything: parsers against the real NOAA fixtures, rules at their limits (Kp 4.33 / 4.67 / 5.67), warning policy, retries, architecture rules, integration tests. Docker must be running for the integration tests.
- **Drill isolation:** `WarningPolicy` tests: an active G5 drill does not block a real G2 warning, a real warning does not block a drill, and a repeat within one track is still blocked.
- **Dead letters and expiry:** a replayed message is processed once; a replayed expired warning is not sent; a delivery that expires between retries is not sent.
- **Contracts:** every event and service is checked against `contracts/`.
- **Links:** with `PUBLIC_BASE_URL` changed, confirmation and unsubscribe links use the new address; an invalid value stops the startup.
- **Full flow:** copy `.env.example` to `.env`, run `docker compose up`, open the dashboard, subscribe, trigger a drill, receive the Telegram message and the email.
- **QA-1:** 100 test subscribers, one drill, compare the stored-data time with the sent time of each delivery. For a drill, the start is the time the drill is accepted.
- **QA-2:** `docker compose stop notification`, trigger 5 drills of rising level (G1–G5) valid for 60 minutes and one real-track test warning that expires after 5 minutes (inserted by the test, not by the drill endpoint). Wait 10 minutes, start it again: 5 warnings sent, 1 marked `Expired`.
- **Portability:** CI builds and tests on Linux; a fresh clone is tested on January 13.
