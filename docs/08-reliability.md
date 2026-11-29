# 8. Reliability (week 44)

Failure points in the Messaging service, and the resilience measures applied to the most critical ones.

## Task 01 — Identified failure points

| # | Failure point | What goes wrong | Impact |
|---|---|---|---|
| 1 | **Channel Management HTTP lookup** (`HttpChannelDirectory`) | Channel service slow, down, or returning 5xx | `POST /api/messages` blocks or fails; no message saved |
| 2 | **No retries on Channel HTTP** (before this week) | One transient blip fails the whole post | Unnecessary 503s under brief outages |
| 3 | **RabbitMQ publish after save** | Broker down/slow after the message is in the repository | Message stored locally, but `MessagePostedEvent` never reaches consumers (partial success → `503`) |
| 4 | **In-memory message store** | Process restart / container recreate | All messages lost |
| 5 | **Direct calls bypass the gateway** | Clients hit `:5001` without JWT | Auth/identity from week 43 is skipped (deployment/network concern) |

Most critical for day-to-day posting: **(1)** and **(2)** — every post with the channel check enabled depends on Channel. **(3)** is already mitigated with publisher confirms + timeout; a full outbox is left as future work.

## Task 02 — Measures implemented

### Architecture layer

Resilience for Channel calls lives on the **outbound `HttpClient`** (infrastructure), not in `MessagesController`. The controller already maps `ChannelServiceUnavailableException` → HTTP `503`.

Library: **`Microsoft.Extensions.Http.Resilience`** (`AddStandardResilienceHandler` on the named Channel client in `Program.cs`).

| Pattern | Setting | Why |
|---|---|---|
| **Timeout** | Attempt 3s, total request 10s | Fail fast instead of hanging on a stuck Channel service |
| **Retry** | 2 retries, 100ms delay, transient/5xx | Absorb brief Channel blips |
| **Circuit breaker** | 50% failure ratio, min 5 calls, 15s break | Stop hammering Channel when it is clearly down |
| **Timeout + publisher confirms** (already present) | EasyNetQ / `RabbitMqClientOptions` | Publish fails within ~10s instead of hanging; confirms that the broker accepted the event |

### Intentionally not built this week

- **Outbox** for the save-then-publish gap — document as known inconsistency; larger than this week’s scope
- **Bulkhead** — one outbound dependency does not justify isolating thread pools yet
- **Publish retries** — risk of duplicate events after a confirm-timeout ambiguity

## How to verify

### Automated (preferred)

```bash
dotnet test Bizcord.sln --filter "FullyQualifiedName~ChannelCheckServiceTests"
```

| Test | What it proves |
|---|---|
| `PostMessage_RetriesTransientChannelFailure_ThenSucceeds` | One Channel `500` then `200` → post succeeds; WireMock sees 2 calls |
| `PostMessage_Returns503_AndPublishesNothing_WhenChannelServiceFails` | Persistent `500` → `503`; 3 Channel attempts (1 + 2 retries) |
| `PostMessage_Returns503_WhenChannelServiceExceedsAttemptTimeout` | Channel delayed 4s (> 3s attempt timeout) → `503`, nothing published |
| Existing unreachable / 404 cases | Still fail closed without publishing |

Enable the channel check in Docker by setting `ChannelService__BaseUrl` on the messaging service (see service README). Without it, `AllowAllChannelDirectory` is used and Channel resilience is idle.

### Manual simulation

1. Start Messaging with `ChannelService__BaseUrl` pointing at a stopped or WireMock port.
2. `POST /api/messages` → expect **503**, no RabbitMQ event.
3. Start Channel (or stub `200`) and post again → **201**.

Circuit breaker: after several failures in a short window, further posts fail fast for the break duration (~15s) even if Channel recovers mid-break — then normal traffic resumes.

## Files touched

| Location | Change |
|---|---|
| `apps/messaging-microservice/src/Messaging.csproj` | Package `Microsoft.Extensions.Http.Resilience` |
| `apps/messaging-microservice/src/Program.cs` | Standard resilience pipeline on Channel `HttpClient` |
| `apps/messaging-microservice/src/Infrastructure/HttpChannelDirectory.cs` | Map timeout / circuit-breaker failures to `ChannelServiceUnavailableException` (→ 503) |
| `apps/messaging-microservice/tests/Service/ChannelCheckServiceTests.cs` | Retry, attempt-count, and timeout simulations |
| `apps/messaging-microservice/README.md` | Pointer to this page |
| `docs/08-reliability.md` | This page |
| `docs/README.md` | Link to doc 08 |

Broker timeout/confirms remain in `packages/MessageClient` (from earlier work); they are part of the reliability story but were not changed this week.
