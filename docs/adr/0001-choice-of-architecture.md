# ADR-0001: Service-oriented architecture

**Status:** accepted, 2026-12-30

## Context

The platform collects NOAA data continuously, evaluates storm risk and notifies subscribers. The parts have different needs: collection must never stop, notification depends on slow external channels, and prediction may later be a Python model. The same measurements are needed by several consumers.

A warning must arrive quickly (QA-1) and must not be lost when a part fails (QA-2). Both are described in [quality-scenarios.md](../quality-scenarios.md).

It must be built by January 15, and it must run with `docker compose up`.

## Decision

We use SOA with four services, one per business capability: Observation, Assessment, Subscription and Notification.

- Their contracts are OpenAPI documents and JSON event schemas, independent of any language.
- They use REST for questions and RabbitMQ for events.
- Each service owns its database.
- They are released together.

## Alternatives

- **Modular monolith.** The strongest alternative: simpler to build, test and run, and often right for a small team. Rejected because all modules share one process, so a crash or memory leak in one also stops data collection (QA-2), and a Python model would need a separate service anyway.
- **Microservices.** Similar failure isolation. Rejected because their main benefit is independent teams and releases, and there is one developer and one release. Separate contracts, pipelines and infrastructure would add cost without benefit.
- **Layered monolith.** Simplest. Rejected because it has the same single point of failure and weaker boundaries around data.
- **Pure event-driven architecture.** Fits the warning flow, but simple questions such as "what is the current Kp?" would need copies of data in every service. We use events only where they help.

## Consequences

**We gain:**

- **Failure isolation.** If Notification stops, Observation and Assessment keep working, and warnings wait in the queue (QA-2).
- **Fast reaction.** Events start the next step immediately, without waiting for a scheduled check (QA-1).
- **Reusable services.** Observation serves both Assessment and the dashboard, and can later serve a Python model.
- **Clear data ownership.** Each service can open only its own database, so a change to its tables does not break the others.
- **Easy to extend.** A new prediction model changes only Assessment, and a new message channel mainly affects Notification.
- **Freedom of language.** The contracts do not depend on C#, so a Python service can use them.

**We pay:**

| Cost | How we handle it |
|---|---|
| More containers to run | One `docker compose up` starts everything |
| Network calls and messages can fail | Outbox, retries and a dead-letter queue |
| Data can be briefly out of date between services | Acceptable: NOAA data is collected every few minutes, and expired warnings are never sent |
| Contracts and code can become different | Contract tests compare them |
| A breaking contract change affects several services | All services are released together |

**Why it is worth it:** the main risk of this platform is losing or delaying a warning during a storm. The gains reduce that risk, while the costs are mostly extra technical work that we can limit and test.
