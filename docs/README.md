# Bizcord analysis and design

Documentation for the Messaging microservice of **Bizcord**, a Discord-like enterprise communication platform (backend only). This is the deliverable for Task 1 (week 36) and doubles as the map of the repository.

## Start here (10-minute read)

| Order | Page | Answers |
|---|---|---|
| 1 | [01-domains.md](01-domains.md) | What are the domains and which one do I own? |
| 2 | [02-service-responsibilities.md](02-service-responsibilities.md) | What does each service do, and not do? |
| 3 | [03-boundaries-and-data-ownership.md](03-boundaries-and-data-ownership.md) | Who owns which data? What crosses a boundary? |
| 4 | [04-interactions.md](04-interactions.md) | How do services talk? Event catalog, message flow (swimlane) |
| 5 | [05-messaging-service-design.md](05-messaging-service-design.md) | Class diagram, REST API, test strategy |
| 6 | [06-work-plan.md](06-work-plan.md) | Swimlane of the weeks, where to find things |
| 7 | [07-api-gateway.md](07-api-gateway.md) | Week 43: Ocelot routing, JWT scopes, `X-UserId` forwarding |
| 8 | [08-reliability.md](08-reliability.md) | Week 44: failure points, Channel timeouts/retries/circuit breaker |
| 9 | [09-security.md](09-security.md) | Week 45: east/west JWT, Vault ApiKey for Channel |
| 10 | [10-saga.md](10-saga.md) | Week 46: orchestrated file-attachment saga |
| 11 | [11-maintainability.md](11-maintainability.md) | Week 47: Fluentd sidecar + HotChocolate GraphQL |

## One-picture summary

```mermaid
flowchart LR
    U([Client]) -- "POST /api/messages" --> MSG["Messaging Service<br/>(implemented)"]
    MSG -- "MessagePostedEvent" --> MQ[("RabbitMQ")]
    MQ --> NOT["Notifications<br/>(design)"]
    MQ --> PRE["Presence<br/>(design)"]
    MQ --> SRC["Search<br/>(design)"]
    MQ --> MOD["Moderation<br/>(design)"]
    MQ --> MED["Media<br/>(design)"]
    MQ --> ANA["Analytics<br/>(design)"]
    MQ --> GW["Realtime Gateway<br/>(design)"]
```

The diagrams use [Mermaid](https://mermaid.js.org/), which GitHub renders directly in the browser.
