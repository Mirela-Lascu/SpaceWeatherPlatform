# Space weather early warning and notification platform

Geomagnetic storms disturb power grids, GPS and radio. NOAA publishes the data, but people must watch it themselves. This platform will collect the data, decide when a storm is happening or likely, and warn subscribers by Telegram and email.

> **Status:** in progress. The Observation service collects and serves real NOAA data. The other services have no features yet.

## Architecture

Service-oriented architecture (SOA) in C# on .NET 10.

| Service | Responsibility |
|---|---|
| Observation | Collects and stores NOAA data |
| Assessment | Decides whether to issue a warning |
| Subscription | Manages subscribers |
| Notification | Sends the messages |

The Portal serves the dashboard. Services will communicate by REST and RabbitMQ, and each one has its own database.

- [ADR-0001: why SOA](docs/adr/0001-choice-of-architecture.md)
- [ADR-0002: one PostgreSQL server, a database per service](docs/adr/0002-database-per-service.md)
- [ADR-0003: messaging](docs/adr/0003-messaging.md)
- [ADR-0004: prediction behind an interface](docs/adr/0004-prediction-behind-an-interface.md)
- [ADR-0005: language-neutral contracts](docs/adr/0005-language-neutral-contracts.md)
- [ADR-0006: Core and Api projects](docs/adr/0006-core-and-api-projects.md)
- [Contracts between the services](contracts/README.md)
- [Quality-attribute scenarios](docs/quality-scenarios.md)

Each service has two projects: `Core` (domain and use cases, no frameworks) and `Api` (web, database, messaging). `Api` references `Core`, never the reverse.

## Run

You need Docker with Docker Compose. At this stage it starts PostgreSQL, RabbitMQ and the Observation service.

1. Copy `.env.example` to `.env` (`cp .env.example .env` works in PowerShell, Linux and macOS) and change the passwords.
2. Run `docker compose up`.
3. After a few seconds, open <http://localhost:8081/api/observations/solar-wind?hours=1> to see the collected data. All addresses are in the [OpenAPI document](contracts/openapi/observation.yaml).
4. Open the RabbitMQ page at <http://localhost:15672> with the user and password from `.env`.

## Test

You need the .NET 10 SDK, and Docker must be running: the integration tests start their own PostgreSQL and RabbitMQ.

```
dotnet test
```

- `Architecture.Tests`: the dependency rules are respected.
- `Observation.Tests`: the parsers read trimmed copies of real NOAA files.
- `Contract.Tests`: the C# events and the running Observation service match `contracts/`.
- `Integration.Tests`: no message is lost or processed twice, even when RabbitMQ restarts, and Observation stores each measurement once.

With the containers running, this checks that each service can open only its own database:

```
docker compose exec -T postgres sh /checks/check-isolation.sh
```
