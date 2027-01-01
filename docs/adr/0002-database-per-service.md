# ADR-0002: One PostgreSQL server with a database per service

**Status:** accepted, 2026-12-31 (written down 2027-01-01)

## Context

Each service must own its data: no service may read another one's tables (REQ-03). If they could, a change to one service's tables would break the others, and the contracts would mean little.

The platform is built by one person and must start with `docker compose up` on an ordinary computer. The amount of data is small: a few updates every few minutes.

## Decision

We run one PostgreSQL 17 server with four databases and four users: `observation`, `assessment`, `subscription` and `notification`.

- Each user owns the database with its name, so the service can create and change its own tables.
- PostgreSQL normally lets every user connect to every database. We remove that right from the four databases, so a service cannot open another service's database even by mistake.
- Each user has its own password, which comes from `.env`. No service receives the administrator's password.
- To get another service's data, a service uses REST or events.

The setup is in [init-databases.sh](../../deploy/postgres/init-databases.sh). CI runs [check-isolation.sh](../../deploy/postgres/check-isolation.sh), which tries all 16 combinations of user and database and accepts only the 4 correct ones.

## Alternatives

- **One PostgreSQL server per service.** The strongest isolation: one server can fail without the others. Rejected because four servers need more memory and configuration, and REQ-03 asks for data ownership, not separate servers. Moving a database to its own server later changes only connection settings, because no service depends on sharing the server.
- **One database with a schema per service.** Can be protected with user rights too. Rejected because one wrong right, or one query that joins two schemas, breaks the boundary unnoticed. PostgreSQL cannot join tables of two databases in an ordinary query, so the boundary is harder to cross by accident.
- **One shared database.** Simplest, and allows joins everywhere. Rejected because it breaks REQ-03.

## Consequences

**We gain:** data ownership enforced by the database and not only by agreement; freedom for each service to change its tables; one server to start, watch and back up.

**We pay:**

| Cost | How we handle it |
|---|---|
| If the server stops, all four services lose their database | Accepted for a local platform. Messages already in RabbitMQ stay there and are tried again. QA-2 is about a service failing, not the database server |
| The services share memory and disk, so one heavy service can slow the others | Small amounts of data. QA-1 is measured with all services running |
| No joins and no shared transactions between services | REST for questions, outbox and events for changes ([ADR-0003](0003-messaging.md)) |
| The setup script runs only when the data volume is empty | Changing a password later needs `docker compose down -v`, which deletes the data. This is written in `.env.example` |
| Users can still connect to PostgreSQL's own default databases | These contain no platform data, and the service users cannot create tables in them |
