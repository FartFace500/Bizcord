# 10. Saga — file attachment (week 46)

Orchestrated saga for “user sends a file that turns out too large,” using the existing `MessageClient` (no Rebus). Collaborating File / Quota / Channel steps are **simulated** in this repository.

## Why orchestration

| | Orchestration (chosen) | Choreography |
|---|---|---|
| Fit for this lab | One place for happy path + compensations | Flow spread across handlers |
| Simulated services | Collaborators only execute commands | Little benefit without real separate teams |
| Saga state | Natural home next to the orchestrator | Harder to answer “where is the saga?” |
| Student scale | Easier to test and document | More wiring mistakes |

Choreography would fit better if File, Quota, and Channel were real services owned by other teams.

## Scenario (happy path)

```text
Step 1  Store temporary file
        Start:    InitiateFileAttachmentSaga → StoreTemporaryFile
        Success:  TemporaryFileStored
        Failure:  TemporaryFileStoreFailed  (saga ends; nothing to compensate)

Step 2  Reserve quota
        Start:    TemporaryFileStored → ReserveQuota
        Success:  QuotaReserved
        Failure:  QuotaRejected → DeleteTemporaryFile

Step 3  Create attachment message (Messaging)
        Start:    QuotaReserved → CreateAttachmentMessage
        Success:  AttachmentMessageCreated
        Failure:  AttachmentMessageFailed → ReleaseQuota + DeleteTemporaryFile

Step 4  Bump channel activity
        Start:    AttachmentMessageCreated → BumpChannelActivity
        Success:  ChannelActivityBumped  (saga complete)
        Failure:  ChannelActivityBumpFailed → DeleteAttachmentMessage + ReleaseQuota + DeleteTemporaryFile
```

**Hard question:** if the message step had also published `MessagePostedEvent`, compensation could delete the row but not un-notify consumers. This lab keeps **saga events separate** from `MessagePostedEvent`, and documents that gap.

## API

| Request | Result |
|---|---|
| `POST /api/messages/with-attachment` | `202 Accepted` + `{ sagaId }`; starts the saga |
| `GET /api/sagas/file-attachment/{sagaId}` | Saga flags, `messageId`, failure reason |

Body example:

```json
{
  "channelId": "11111111-1111-1111-1111-111111111111",
  "authorId": "22222222-2222-2222-2222-222222222222",
  "content": "See attached",
  "fileName": "notes.pdf",
  "fileSizeBytes": 12000,
  "simulateFailureAt": null
}
```

Lab failures: set `simulateFailureAt` to `file`, `quota`, `message`, or `channel`.  
Quota also rejects when `fileSizeBytes > 5000000` (simulates “too large”).

## How to verify

```bash
docker compose -f apps/messaging-microservice/docker-compose.yml up --build
# Swagger: http://localhost:5001/swagger → POST /api/messages/with-attachment
# then GET /api/sagas/file-attachment/{sagaId}
```

Automated:

```bash
dotnet test --filter FullyQualifiedName~FileAttachmentSagaTests
```

With `FakeMessageClient`, the handler chain runs in-process during publish, so the saga usually reaches a terminal state before the 202 response returns.

## Contracts and state

- Messages: `packages/Shared.Contracts/Sagas/FileAttachment/`
- State: `FileAttachmentSagaState` + in-memory `IFileAttachmentSagaStateRepository`
- Orchestrator: `Saga/FileAttachmentSagaOrchestrator.cs`
- Simulated handlers: `Saga/Simulated*.cs`

## Files touched

| Location | Change |
|---|---|
| `packages/Shared.Contracts/Sagas/FileAttachment/` | Saga commands/events |
| `apps/messaging-microservice/src/Saga/` | Orchestrator + simulated handlers |
| `apps/messaging-microservice/src/Domain/FileAttachmentSagaState.cs` | Saga state |
| `apps/messaging-microservice/src/Domain/IFileAttachmentSagaStateRepository.cs` | Port |
| `apps/messaging-microservice/src/Infrastructure/InMemoryFileAttachmentSagaStateRepository.cs` | In-memory store |
| `apps/messaging-microservice/src/Domain/IMessageRepository.cs` (+ impl) | `Delete` for compensation |
| `apps/messaging-microservice/src/Controllers/FileAttachmentSagaController.cs` | Start + status API |
| `apps/messaging-microservice/src/Controllers/Dtos.cs` | Request/status DTOs |
| `apps/messaging-microservice/src/Program.cs` | Register handlers |
| `apps/messaging-microservice/tests/Api/FileAttachmentSagaTests.cs` | Happy + compensate paths |
| `docs/10-saga.md` | This page |

Next week (47): Fluentd logging sidecar + GraphQL presentation layer.
