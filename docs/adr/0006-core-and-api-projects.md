# ADR-0006: Two projects per service, Core and Api

**Status:** accepted, 2026-12-31 (written down 2027-01-01). The projects and the tests exist. The Core projects are still empty and are filled as each service is built.

## Context

SOA says how the services are divided and how they communicate. It does not say how the inside of a service is organised.

The important part of this platform is its rules, for example when a storm warning is issued and when it is a repeat. They must be easy to read and to test without a database, a broker or NOAA. The course also asks that the domain does not depend on the framework or the database, and that controllers contain no business logic (REQ-02).

## Decision

We combine two styles: **SOA between the services, and ports and adapters (hexagonal) inside each service.** Each service has two projects with one rule: `Api → Core`, never the reverse.

| Project | Contains | May use |
|---|---|---|
| `Core` | Domain, use cases, and interfaces for what it needs from outside (the ports) | Plain C#, plus the small logging and options packages |
| `Api` | Controllers, database, HTTP clients, message handlers, workers (the adapters) | ASP.NET, EF Core, `SpaceWeather.Contracts`, `SpaceWeather.Messaging` |

Example: in Assessment, `IStormPredictor` belongs in `Core`. The storm rules use it without knowing whether the prediction comes from NOAA or, later, from a Python model.

`Core` does not use the shared contracts either. A change to a message format then affects only the `Api` project, which translates messages into domain objects.

**The rule is enforced, not only agreed:**

- The compiler: `Core` has no reference to `Api`, ASP.NET, EF Core or RabbitMQ, so code that uses them does not compile.
- `Architecture.Tests`: fail if someone adds such a reference to `Core`, if one service references another, or if a controller uses the database directly.

The Portal has one project, because it has no business logic.

## Alternatives

- **One project per service, with folders.** Less to set up. Rejected because folders stop nobody: a storm rule could use the database directly and it would still compile.
- **Four projects per service (Domain, Application, Infrastructure, Api), as often seen in Clean Architecture.** Stricter separation. Rejected because it means 16 projects instead of 8 for small services. The most important boundary, between the rules and the technology, is already there with two.
- **Classic layers (web → logic → database).** Well known. Rejected because the logic would depend on the database layer, which is the wrong direction for REQ-02.

## Consequences

**We gain:** storm rules that can be tested in milliseconds without Docker; a database, a channel or a prediction model that can be replaced without changing the rules; the same structure in all four services, so knowing one means knowing them all.

**We pay:**

| Cost | How we handle it |
|---|---|
| More interfaces, and code that translates between messages, database and domain | Interfaces only where `Core` needs something from outside |
| `Api` mixes several technical parts (web, database, messaging) | Separate folders inside `Api`. A test keeps controllers away from the database |
| Subscription has few rules, so the split helps it less | Accepted, to keep all services the same |
