# 11. Maintainability & decoupling (week 47)

Logging sidecar (Fluentd) and a GraphQL presentation layer (HotChocolate) on the Messaging service.

## Task 01 — Fluentd logging sidecar

### Idea

Messaging keeps writing normal ASP.NET logs to **stdout**. Docker’s **fluentd** logging driver ships those lines to a **Fluentd** sidecar (forward protocol on port 24224). Fluentd reprints them to its own stdout — standing in for a central log system. Shipping stays outside the app code.

On Docker Desktop (Windows/Mac), mounting `/var/lib/docker/containers` into Fluentd fails with `Permission denied`, so this stack uses the logging driver instead of tailing JSON log files on disk.

### Compose

In `apps/messaging-microservice/docker-compose.yml`:

- `messaging.logging.driver: fluentd` → `127.0.0.1:24224`, tag `messaging`, `fluentd-async: true`
- `fluentd` service with `fluentd/fluent.conf` (forward input → stdout)

### Verify

```bash
docker compose -f apps/messaging-microservice/docker-compose.yml up --build
# Call the API so Messaging logs something, then:
docker compose -f apps/messaging-microservice/docker-compose.yml logs fluentd
```

Messaging log lines should appear in the Fluentd container output (tag `messaging`).
Timestamps in Fluentd are **UTC** (e.g. `17:31` UTC ≈ `18:31` local on UTC+1).
A successful POST/GET writes app lines such as `Posted message …` / `Get message …` — Fluentd only reprints what Messaging writes to stdout.


## Task 02 — GraphQL presentation layer

### Idea

REST remains the core HTTP API. GraphQL is a **same-process** BFF-style surface at `/graphql` for UI-shaped queries. Both call **`MessageService`** (shared application layer).

| GraphQL | Maps to |
|---|---|
| `message(id)` | Get one message |
| `messages` | Demo list of in-memory messages |
| `postMessage(input)` | Same post rules as REST (channel check, broker publish) |

HotChocolate **14.3.4** (works on .NET 8).

### Try it

1. Start the service (Compose or `dotnet run`).
2. Open http://localhost:5001/graphql (Nitro / Banana Cake Pop).
3. Click **Create Document** and paste "http://localhost:5001/graphql" into **HTTP Endpoint** and leave the other fields empty.
4. Example to run:

```graphql
mutation {
  postMessage(input: {
    channelId: "11111111-1111-1111-1111-111111111111"
    authorId: "22222222-2222-2222-2222-222222222222"
    content: "Hello GraphQL"
  }) {
    messageId
    content
  }
}

query {
  messages { messageId content authorId }
}
```

Automated: `dotnet test --filter FullyQualifiedName~GraphQlMessageTests`.

