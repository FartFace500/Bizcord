# 7. API gateway (week 43)

How the Messaging service is reached through the standalone Ocelot API gateway: routing, JWT auth, scopes, and claim forwarding.

The gateway is **not** part of this repository. Clone and configure it next to Bizcord:

```text
...\SYS\
  Bizcord\          ← this repo (Messaging provider)
  api-gateway\      ← https://github.com/patrickstolc/api-gateway (team clone)
```

## Design decisions

| Choice | Why |
|---|---|
| Upstream paths `/messages` and `/messages/{id}` | Short client-facing paths; downstream keeps the existing `/api/messages` REST shape |
| Auth on **POST** and **GET** | Both mutating and reading message data require an authenticated caller |
| Scopes `message.write` / `message.read` | Fine-grained Ocelot `AllowedScopes` (fits the course faucet claim model better than a single role for both verbs) |
| `X-UserId` from JWT `sub` | Client cannot spoof author identity on gateway routes; the gateway strips client `X-UserId` before transforming claims |
| `sub` must be a GUID | Messaging stores `AuthorId` as `Guid`; use a GUID string in the faucet `sub` claim |
| Unprotected `/messaging/health` | Lets you check reachability through the gateway without a token |
| Downstream `host.docker.internal:5001` | Gateway runs in Docker; Messaging is published on the host at port 5001 |

Direct calls to `http://localhost:5001` still work without a token (local tests and Swagger). Do not trust `X-UserId` in a real deployment unless the network blocks bypass of the gateway.

## Routes (gateway)

Configured in `api-gateway/src/Configuration/ocelot.messaging.json` (the example route file is emptied so it does not collide).

| Upstream (gateway `:8080`) | Downstream (Messaging `:5001`) | Auth |
|---|---|---|
| `POST /messages` | `POST /api/messages` | Bearer + scope `message.write` + `X-UserId` |
| `GET /messages/{id}` | `GET /api/messages/{id}` | Bearer + scope `message.read` + `X-UserId` |
| `GET /internal/messages/{id}` | `GET /api/internal/messages/{id}` | Bearer + role `internal-service` (week 45) |
| `GET /messaging/health` | `GET /health` | none |

## How to run and verify

### 1. Start Messaging

From the Bizcord repository root:

```bash
docker compose -f apps/messaging-microservice/docker-compose.yml up --build
```

Swagger: http://localhost:5001/swagger

### 2. Start the gateway

```bash
cd ../api-gateway
docker compose up --build
```

Swagger / faucet: http://localhost:8080/swagger

Rebuild the gateway after any change under `src/Configuration/`.

### 3. Token from the faucet

`sub` must be a GUID (this becomes `AuthorId` / `X-UserId`):

```bash
curl -sS -X POST http://localhost:8080/faucet \
  -H "Content-Type: application/json" \
  -d "{\"claims\":{\"sub\":\"22222222-2222-2222-2222-222222222222\",\"role\":\"member\",\"scope\":\"message.write message.read\"}}"
```

Copy the response `value` into `Authorization: Bearer <token>`.

The local gateway clone splits a space-separated `scope` string into multiple `scope` claims so one token can satisfy both `message.write` and `message.read`.

### 4. Happy path through the gateway

```bash
# POST (omit authorId — gateway supplies X-UserId from sub)
curl -i -X POST http://localhost:8080/messages \
  -H "Authorization: Bearer PASTE_TOKEN" \
  -H "Content-Type: application/json" \
  -d "{\"channelId\":\"11111111-1111-1111-1111-111111111111\",\"content\":\"Hello via gateway\"}"

# GET (use messageId from the POST response)
curl -i http://localhost:8080/messages/MESSAGE_ID \
  -H "Authorization: Bearer PASTE_TOKEN"
```

Expected: same status codes and bodies as calling Messaging directly, with `authorId` equal to the faucet `sub`.

### 5. Negative checks

| Case | Expected |
|---|---|
| Protected route, no `Authorization` header | **401** |
| Invalid / garbage Bearer token | **401** |
| Valid token missing the required scope (e.g. only `message.read` on POST) | **403** |
| Client sends `X-UserId` spoofing another user | Gateway strips it; Messaging sees the claim-derived id |

Compare with a direct call (bypasses auth):

```bash
curl -i -X POST http://localhost:5001/api/messages \
  -H "Content-Type: application/json" \
  -d "{\"channelId\":\"11111111-1111-1111-1111-111111111111\",\"authorId\":\"22222222-2222-2222-2222-222222222222\",\"content\":\"direct\"}"
```

## Messaging change for claim forwarding

`MessagesController` prefers `X-UserId` over body `authorId` when the header is present and is a non-empty GUID. Body `authorId` remains for direct/local use and existing tests.

## Files touched

| Location | Change |
|---|---|
| `api-gateway/src/Configuration/ocelot.messaging.json` | Messaging routes, scopes, claim headers |
| `api-gateway/src/Configuration/ocelot.example.json` | Routes cleared (starter stub removed) |
| `apps/messaging-microservice/src/Controllers/MessagesController.cs` | Resolve author from `X-UserId` |
| `apps/messaging-microservice/src/Controllers/Dtos.cs` | `AuthorId` optional when header is set |
| `apps/messaging-microservice/tests/Controllers/MessagesControllerTests.cs` | Header override / invalid header cases |
| `docs/07-api-gateway.md` | This page |

Next week (44): reliability — failure points and mitigation in Messaging.
