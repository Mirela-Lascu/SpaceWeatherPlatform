# Contracts

This folder is the source of truth for communication between services. It does not depend on C#: a service in any language can use the platform with these files only.

- `events/`: one JSON Schema (draft 2020-12) per event, plus `envelope.schema.json` for the fields that all events share. Each schema contains an example.
- `openapi/`: one OpenAPI 3.1 document per service, added when the service is built. So far: [Observation](openapi/observation.yaml) and [Assessment](openapi/assessment.yaml).

## Events

| Event | Routing key | From → to | Meaning |
|---|---|---|---|
| ObservationsRecorded | `observations.recorded.v1` | Observation → Assessment | New data was stored |
| WarningIssued | `warning.issued.v1` | Assessment → Notification | Subscribers must be warned |
| SubscriptionRequested | `subscription.requested.v1` | Subscription → Notification | An email address must be confirmed |

## RabbitMQ

- Events are published to the durable topic exchange `space-weather.events`.
- The routing key is `{type}.v{version}`.
- The body is JSON in UTF-8. Messages are persistent and have the content type `application/json`.

Each consuming service owns three durable queues, here for a service named `assessment`:

| Queue | Purpose |
|---|---|
| `assessment` | The main queue, bound to the exchange with the routing keys the service wants |
| `assessment.retry` | Failed messages wait here for 30 s, then RabbitMQ returns them to the main queue |
| `assessment.dead-letter` | Messages that failed 40 times or cannot be read. They wait for a person |

The header `x-failed-attempts` counts the failures and `x-last-error` gives the last reason. Both are internal to the consuming service.

## Rules for publishers

1. Save the event in the same database transaction as the data it describes (outbox).
2. Publish with the `mandatory` flag and wait for the broker's confirmation. If no queue received the event, keep it and try again.
3. Use the same `messageId` every time the event is sent again.

## Rules for consumers

1. An event can arrive more than once and in any order. Remember each processed `messageId` and skip repeats.
2. Ignore fields you do not know.
3. Check `validUntil` or `expiresAt` before acting, because an event can be old.

## Rules for the format

- Names are in camelCase, and values from a fixed list are text.
- Times are in UTC and end in `Z`.
- No .NET type names.

## Changing a contract

- Adding an optional field is allowed in the same version.
- Anything else needs a new version and a new file: removing or renaming a field, changing its type, making it required, or adding a value to a fixed list (old consumers would not understand it).
