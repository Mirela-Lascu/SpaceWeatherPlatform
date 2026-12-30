# Quality-attribute scenarios

These are targets. The measured results are added when the platform is complete.

## QA-1: Performance (timely warning)

| | |
|---|---|
| Source | Observation service |
| Stimulus | Stores new data that shows a storm of G1 or higher |
| Artifact | Assessment, Subscription, Notification, RabbitMQ |
| Environment | Normal operation, 100 confirmed subscribers |
| Response | A warning is issued and handed to the channel for every matching subscriber |
| **Measure** | **95% of messages handed over within 60 s of the data being stored; 100% within 2 min** |

**How the architecture answers it:** events instead of scheduled checks between services, and parallel sending in Notification.

## QA-2: Reliability (a service fails during a storm)

| | |
|---|---|
| Source | Infrastructure fault |
| Stimulus | Notification is down for 10 minutes while 5 warnings are issued |
| Artifact | Notification, RabbitMQ, outbox |
| Environment | Storm in progress |
| Response | Observation and Assessment continue; warnings wait in the queue; after the restart the valid ones are sent and the expired ones are marked `Expired` |
| **Measure** | **0 valid warnings lost; all sent within 2 min of restart; exactly 1 delivery row per warning and subscriber; 0 expired warnings sent** |

**How the architecture answers it:** separate processes, durable queues, an outbox, idempotent consumers and an expiry check before sending.

**Known limit:** a crash between sending and saving "sent" can repeat one message. For warnings, a repeat is better than a loss.
