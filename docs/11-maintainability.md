# 11. Maintainability & decoupling (week 47)

Logging sidecar (Fluentd) and a GraphQL presentation layer (HotChocolate) on the Messaging service.

## Task 01 — Fluentd logging sidecar

### Idea

Messaging keeps writing normal ASP.NET logs to **stdout**. A **Fluentd** container reads Docker’s JSON log files and reprints them to its own stdout — standing in for a central log system. Shipping stays outside the app code.

### Compose

In `apps/messaging-microservice/docker-compose.yml`:

- `messaging.logging.driver: json-file`
- `fluentd` service with `fluentd/fluent.conf`
- Volume: `/var/lib/docker/containers` → `/fluentd/log/containers:ro` (teacher-style)

Config (`fluentd/fluent.conf`): `tail` those JSON logs → `<match **> @type stdout`.

### Verify

```bash
docker compose -f apps/messaging-microservice/docker-compose.yml up --build
# Call the API so Messaging logs something, then:
docker compose -f apps/messaging-microservice/docker-compose.yml logs fluentd
```

You should see Messaging log lines appear in the Fluentd container output.

**Windows / Docker Desktop:** if the containers mount looks empty and Fluentd shows nothing, the Linux VM path may not be exposed the same way — tweak the volume or logging driver later; the design (stdout → sidecar → “central” stdout) stays the same.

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
3. Example:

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

## Files touched

| Location | Change |
|---|---|
| `apps/messaging-microservice/fluentd/fluent.conf` | Tail Docker logs → stdout |
| `apps/messaging-microservice/docker-compose.yml` | Fluentd sidecar + json-file logging |
| `apps/messaging-microservice/src/Domain/MessageService.cs` | Shared post/get/list for REST + GraphQL |
| `apps/messaging-microservice/src/Domain/IMessageRepository.cs` (+ impl) | `GetAll` for demo list |
| `apps/messaging-microservice/src/Controllers/MessagesController.cs` | Uses `MessageService` |
| `apps/messaging-microservice/src/GraphQL/` | Queries + mutations |
| `apps/messaging-microservice/src/Program.cs` | GraphQL server + `MapGraphQL` |
| `apps/messaging-microservice/src/Messaging.csproj` | HotChocolate.AspNetCore |
| `apps/messaging-microservice/tests/Api/GraphQlMessageTests.cs` | Post + get + list |
| `docs/11-maintainability.md` | This page |

Weeks 43–47 for this assignment track are complete on branch `feat/sys-weeks-43-47`.
