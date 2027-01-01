# ADR-0003: RabbitMQ with outbox and idempotent consumers

**Status:** accepted, 2027-01-01

## Context

Services tell each other that something happened: new data was stored, a warning was issued, a subscription was requested. A warning must not be lost when a service or the broker is down (QA-2), and it must arrive quickly (QA-1).

Two problems cannot be avoided:

1. A database and a broker cannot be changed in one transaction. A crash between "save" and "send" would lose the event.
2. A broker that never loses messages sometimes delivers one twice.

## Decision

We use RabbitMQ and one small shared library, `SpaceWeather.Messaging`, written on the official client.

- **Outbox.** The event is saved in the same transaction as the data. A worker sends it and deletes the row only after RabbitMQ confirms it.
- **Idempotent consumer.** The message ID and the result of the work are saved in one transaction. A message whose ID is already saved is skipped.
- **Retry and dead letters.** A failed message waits 30 s and returns. After 40 failures, or at once if it is unreadable, it goes to a dead-letter queue. An operator can send the dead letters back.

The names and rules are in [contracts/README.md](../../contracts/README.md), so a service in another language can follow them.

## Alternatives

- **REST calls only.** No broker to run. Rejected because the sender would have to wait for the receiver, and keep and repeat the calls when it is down.
- **Publish directly after saving, without an outbox.** Less code. Rejected because a crash at the wrong moment loses a warning, and nobody would notice.
- **MassTransit or a similar library.** Offers all of this ready-made. Rejected because this project needs only a small part of it, its default message format is not the one in our contracts, and the patterns would be hidden in a project meant to show them.
- **Kafka.** Keeps a history of events and handles very large volumes. Rejected because we have a few messages per minute and need retries per message, which a queue does more simply.

## Consequences

**We gain:** no event is lost if a service, the broker or the network fails for a while; the database work of each message is done once; a service can be down without stopping the others.

**We pay:**

| Cost | How we handle it |
|---|---|
| Our own messaging code to maintain | It is small, and tested with a real database and a real broker, including a restart |
| The outbox is checked every second, so an event can wait up to 1 s | Small compared with the 60 s limit of QA-1 |
| Only database work is protected from repeats | A handler never sends emails. Notification stores deliveries, and a separate worker sends them |
| Events can arrive in a different order | Each event is complete by itself and has a time |
| Messages are processed one at a time per service | Enough for a few messages per minute |
| One broker, without a copy on another server | Acceptable for a local platform. Queues are on disk and events wait in the outbox, but losing the disk loses the messages in the queues |
