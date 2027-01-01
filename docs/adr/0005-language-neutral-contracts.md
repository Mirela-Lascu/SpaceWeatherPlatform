# ADR-0005: Language-neutral contracts

**Status:** accepted, 2027-01-01. The event schemas are built. The OpenAPI documents are added with each service.

## Context

The services depend on each other only through messages and REST calls, so the format of these must be clear and stable. A Python prediction model may be added later and must be able to use the platform without any C# code.

## Decision

The [contracts/](../../contracts/README.md) folder is the source of truth, and it does not depend on a programming language.

- **Events:** one JSON Schema per event, plus one for the envelope that all events share.
- **REST:** one OpenAPI document per service, written before the service.
- **RabbitMQ names, and the rules for publishers and consumers:** in the README of the folder.
- **Versions:** adding an optional field is allowed. Any other change needs a new version.

`SpaceWeather.Contracts` is only the C# form of these files. It is written by hand, and tests compare the two: each event schema must have a C# class and the reverse, and C# must read the example of each schema and write back the same message.

## Alternatives

- **A shared C# library as the contract.** Least work, and the compiler checks it. Rejected because a Python service could not use it, and the message format would depend on how a C# library writes JSON.
- **Generate the schemas from the C# classes.** Always equal. Rejected because the code would then decide the contract: renaming a property would silently change it for everyone.
- **Generate the C# classes from the schemas.** Also always equal, and the contract stays first. Rejected because it adds a tool and generated code for only three small events. It would be the better choice with many events.
- **Protobuf or Avro.** Smaller messages and strict rules for changes. Rejected because the messages are few and small, and JSON can be read directly in the RabbitMQ page and in a browser.

## Consequences

**We gain:** a service in any language can join using only this folder; a contract change is visible in Git as a change to a contract file; each schema contains an example, which also serves as documentation.

**We pay:**

| Cost | How we handle it |
|---|---|
| Each event is described twice, in the schema and in C# | Contract tests fail if they differ |
| Messages are not checked against the schema while the platform runs | C# refuses missing fields, unknown values and times not in UTC, and the message goes to the dead-letter queue |
| All services use the same C# contract library | It contains only the message format, no business logic, and the services are released together ([ADR-0001](0001-choice-of-architecture.md)) |
