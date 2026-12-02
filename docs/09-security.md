# 9. Security (week 45)

East/west JWT protection for service-to-service reads, and HashiCorp Vault for the Channel API key.

## Task 01 — East / west security

### Design

| Surface | Who calls | Auth |
|---|---|---|
| `POST/GET /api/messages` (gateway `/messages`) | End users (north/south, week 43) | Gateway scopes `message.write` / `message.read` |
| `GET /api/internal/messages/{id}` (gateway `/internal/messages/{id}`) | Other microservices | JWT Bearer + role `internal-service` on **gateway and Messaging** |
| `GET /health` | Anyone | none |

Mechanism: **JWT** with claim `role: internal-service`. Messaging validates tokens with the same classroom demo signing key as the local api-gateway faucet (`AuthenticationProviderKey`). That key is for local teaching only.

Protecting the service itself matters because direct calls to `:5001` bypass the gateway.

### Gateway route

In `api-gateway/src/Configuration/ocelot.messaging.json`:

- Upstream `GET /internal/messages/{id}` → downstream `GET /api/internal/messages/{id}`
- `AuthenticationProviderKeys: ["Bearer"]`
- `RouteClaimsRequirement: { "role": "internal-service" }`

### Verify east/west

1. Start Messaging and the gateway (see [07-api-gateway.md](07-api-gateway.md)).
2. Post a message (user token with `message.write`) and note `messageId`.
3. Request an internal token from the faucet:

```bash
curl -sS -X POST http://localhost:8080/faucet \
  -H "Content-Type: application/json" \
  -d "{\"claims\":{\"sub\":\"33333333-3333-3333-3333-333333333333\",\"role\":\"internal-service\"}}"
```

4. Call through the gateway:

```bash
curl -i http://localhost:8080/internal/messages/MESSAGE_ID \
  -H "Authorization: Bearer PASTE_INTERNAL_TOKEN"
```

| Case | Expected |
|---|---|
| No token | **401** |
| Token with `role: member` | **403** (gateway and/or service) |
| Token with `role: internal-service` | **200** |
| Direct `GET http://localhost:5001/api/internal/messages/{id}` without token | **401** |

Automated: `dotnet test --filter FullyQualifiedName~InternalMessagesAuthTests`.

## Task 02 — HashiCorp Vault (ApiKey)

### Placement

Vault runs in the **same** Compose file as RabbitMQ and Messaging:

- Config: `apps/messaging-microservice/vault/config.hcl`
- UI / API on the host: `http://127.0.0.1:8200`
- From the Messaging container: `VAULT_ADDR=http://vault:8200`

Same classroom flow as the handout (file storage, TLS off, init/unseal). The difference is integration with your stack instead of a standalone Vault-only folder.

### Init, secret, and app token (once)

```bash
docker compose -f apps/messaging-microservice/docker-compose.yml up -d vault
```

1. Open http://localhost:8200 — initialize with Key Shares = 3, Threshold = 2. Save root token and unseal keys **outside the repo**.
2. Unseal with two keys, sign in with the root token.
3. In a Vault shell:

```bash
docker compose -f apps/messaging-microservice/docker-compose.yml exec vault sh
vault login
vault secrets enable -path=secret kv-v2
vault kv put secret/messaging ApiKey=classroom-demo-only
printf 'path "secret/data/messaging" { capabilities = ["read"] }' | vault policy write messaging-read -
vault token create -policy=messaging-read -no-default-policy -ttl=1h
exit
```

4. Put the **application** token into the environment for Messaging (do not commit it):

```powershell
$env:VAULT_TOKEN = "paste-app-token"
# or uncomment VAULT_TOKEN under messaging in docker-compose for a local-only run
```

Restart Messaging so startup can call Vault.

### How Messaging uses the secret

At startup, `VaultApiKeyLoader` reads KV v2 `secret/data/messaging` → field `ApiKey`.  
`HttpChannelDirectory` sends it as **`X-Api-Key`** on Channel lookups when the channel check is enabled.

If `VAULT_TOKEN` / `VAULT_ADDR` are missing, it falls back to `ChannelService:ApiKey` (tests and local without Vault). The secret value is never logged.

### Verify Vault

| Check | Expected |
|---|---|
| Valid app token, secret present | Startup log: ApiKey loaded (value not shown); Channel calls include `X-Api-Key` |
| Invalid token | Startup fails with Vault 403 |
| App token on another path / write | 403 |
| `docker compose restart vault` while sealed | Reads fail until you unseal again with the same keys |

Automated (config fallback, no live Vault): `ChannelApiKeyForwardingTests` asserts the header reaches WireMock.

## Files touched

| Location | Change |
|---|---|
| `apps/messaging-microservice/src/Controllers/InternalMessagesController.cs` | East/west GET + `[Authorize(Roles = "internal-service")]` |
| `apps/messaging-microservice/src/Program.cs` | JWT Bearer auth; Vault ApiKey resolve; wire secrets into Channel client |
| `apps/messaging-microservice/src/Infrastructure/VaultApiKeyLoader.cs` | KV v2 HTTP read + config fallback |
| `apps/messaging-microservice/src/Infrastructure/ChannelClientSecrets.cs` | Holds ApiKey |
| `apps/messaging-microservice/src/Infrastructure/HttpChannelDirectory.cs` | Sends `X-Api-Key` |
| `apps/messaging-microservice/src/appsettings.Development.json` | Classroom signing key |
| `apps/messaging-microservice/src/Messaging.csproj` | JwtBearer package |
| `apps/messaging-microservice/docker-compose.yml` | Vault service + `VAULT_ADDR` |
| `apps/messaging-microservice/vault/config.hcl` | Vault server config |
| `api-gateway/.../ocelot.messaging.json` | Internal route + role requirement |
| `apps/messaging-microservice/tests/...` | Internal auth + ApiKey header tests |
| `docs/09-security.md` | This page |

Next week (46): saga workflow design and implementation.
