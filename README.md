# Space weather early warning and notification platform

Geomagnetic storms disturb power grids, GPS and radio. NOAA publishes the data, but people must watch it themselves. This platform will collect the data, decide when a storm is happening or likely, and warn subscribers by Telegram and email.

> **Status:** project skeleton. The services start but have no features yet.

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
- [Quality-attribute scenarios](docs/quality-scenarios.md)

Each service has two projects: `Core` (domain and use cases, no frameworks) and `Api` (web, database, messaging). `Api` references `Core`, never the reverse.

## Run

You need Docker with Docker Compose. At this stage it starts PostgreSQL and RabbitMQ.

1. Copy `.env.example` to `.env` (`cp .env.example .env` works in PowerShell, Linux and macOS) and change the passwords.
2. Run `docker compose up`.
3. Open the RabbitMQ page at <http://localhost:15672> with the user and password from `.env`.

## Test

You need the .NET 10 SDK.

```
dotnet test
```

The architecture tests check that the dependency rules are respected. With the containers running, this checks that each service can open only its own database:

```
docker compose exec -T postgres sh /checks/check-isolation.sh
```
