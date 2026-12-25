# Contract: Configuration and Secrets

The deployer's interface to Winnow. Settings use .NET configuration keys (`:`
separated). Environment variables use `__` in place of `:`. **Secrets** are read only
from files in `/run/secrets/`, where each file name is the configuration key with `__`
(research R12). Startup fails with a clear message if a required value is missing or
invalid. Secret values are never logged.

All example values are placeholders.

## General

| Key | Required | Default | Notes |
|---|---|---|---|
| `Winnow:PublicBaseUrl` | when `oidc` | — | e.g. `https://winnow.example.com`. Used for redirects and callbacks, and to set `Secure` cookies |
| `Winnow:DataDirectory` | no | `/data` | SQLite DB, and the `keys/` directory when no `DataProtection:Key` secret is set |
| `Winnow:GistLanguage` | no | `en` | BCP-47; one language for all gists (FR-012c) |
| `Winnow:Workers` | no | `2` | Concurrent processing workers |
| `Winnow:TimestampToleranceSeconds` | no | `15` | Snap tolerance for key points (research R5) |
| `Winnow:MinimumSpokenWords` | no | `20` | Fewer spoken words than this (sound tags like `[Music]` don't count) fails the item as `insufficient_speech` |
| `Winnow:SecretsDirectory` | no | `/run/secrets` | Where secret files are read from (mainly for tests and local runs) |
| `Winnow:LeaseMinutes` | no | `15` | How long a worker owns an item before another may take it over |
| `Winnow:EventHeartbeatSeconds` | no | `15` | Interval of the `alive` events on `/api/v1/events` (research R8, changed by [spec 004](../../004-interface-rearchitecture/contracts/api.md)) |

## Database (FR-037a, research R7)

| Key | Required | Default | Notes |
|---|---|---|---|
| `Database:Provider` | no | `sqlite` | `sqlite` or `postgres` |
| `Database:SqliteJournalMode` | no | `wal` | `wal` for local disks; `delete` for NFS/CIFS shared volumes |
| `Database:ConnectionString` | when `postgres` | — | **Secret.** e.g. `Host=db.example.internal;Database=winnow;Username=winnow;Password=…` |

To run on **any swarm node**, use `postgres` **and** set the `DataProtection:Key` secret.
With `sqlite`, pin the service to the node holding the volume.

## Network (FR-035)

| Key | Required | Default | Notes |
|---|---|---|---|
| `Network:TrustedProxies` | no | empty | IP addresses allowed to set `X-Forwarded-*` |
| `Network:TrustedNetworks` | no | empty | CIDRs, e.g. a Swarm overlay network `10.0.0.0/8` |

If both are empty, forwarded headers are ignored.

## Authentication (FR-026 – FR-032)

| Key | Required | Default | Notes |
|---|---|---|---|
| `Auth:Mode` | **yes** | — | `none`, `forms` or `oidc`. No default (FR-026) |
| `Auth:SessionLifetime` | no | `30.00:00:00` | Sliding |
| `Auth:Forms:Username` | when `forms` | — | |
| `Auth:Forms:PasswordHash` | when `forms` | — | **Secret.** Generate with `docker run --rm -it <image> hash-password` |
| `Auth:Oidc:Authority` | when `oidc` | — | Issuer URL; discovery at `/.well-known/openid-configuration` |
| `Auth:Oidc:ClientId` | when `oidc` | — | |
| `Auth:Oidc:ClientSecret` | when `oidc` | — | **Secret** |
| `Auth:Oidc:Scopes` | no | `openid profile email` | |
| `Auth:Oidc:AllowedClaim` | when `oidc` | — | `sub` or `email` |
| `Auth:Oidc:AllowedValue` | when `oidc` | — | The single identity allowed in |
| `Auth:Oidc:CallbackPath` | no | `/signin-oidc` | Register `{PublicBaseUrl}/signin-oidc` at the IdP |
| `DataProtection:Key` | no | — | **Secret.** Base64 256-bit key; generate with `docker run --rm <image> generate-key`. If set, sessions are valid on any node. If absent, a key is generated in `{DataDirectory}/keys` (FR-034a) |

## LLM providers and tasks (Principle III, FR-017)

Providers are named (any name). Tasks refer to providers by name.

| Key | Required | Notes |
|---|---|---|
| `Llm:Providers:{name}:Type` | yes | `openai-compatible` or `anthropic` |
| `Llm:Providers:{name}:BaseUrl` | for `openai-compatible` | e.g. `https://api.openai.com/v1`, Azure `https://{resource}.openai.azure.com/openai/v1/`, a LiteLLM or OpenRouter URL, or a local Ollama `http://ollama:11434/v1`. For `anthropic`, optional: defaults to `https://api.anthropic.com`; Claude on Azure is `https://{resource}.services.ai.azure.com/anthropic`, and on Amazon Bedrock `https://bedrock-runtime.{region}.amazonaws.com/anthropic` |
| `Llm:Providers:{name}:ApiKey` | usually | **Secret.** May be omitted for keyless local endpoints |
| `Llm:Providers:{name}:TimeoutSeconds` | no | Default `120` |
| `Llm:Tasks:gist:Provider` | yes | Provider name |
| `Llm:Tasks:gist:Model` | yes | Model identifier as the provider expects it (on Azure, the deployment name) |
| `Llm:Tasks:gist:InputTokenLimit` | yes | Used for sectioning (FR-015a) |
| `Llm:Tasks:gist:MaxOutputTokens` | no | Default `4000` (`2000` before spec 003) |
| `Llm:Tasks:gist:StructuredOutput` | no | `native` (default) or `prompt` |
| `Llm:Tasks:section-summary:*` | no | Same keys as above; falls back to `gist` |
| `Llm:Tasks:verdict:*`, `Llm:Tasks:additions:*` | no | Spec 003. Same keys as above; fall back to `gist` |
| `Llm:CharsPerToken` | no | Default `3.0`; conservative estimate used only for sectioning |

### Example: Azure model inference (Microsoft Foundry)

Azure needs no special provider type. Use the resource's v1 endpoints and an API key from
the deployment's details page in the Foundry portal. Entra ID (token) auth is not supported
yet.

```text
# A GPT or other OpenAI-format deployment
Llm__Providers__azure__Type=openai-compatible
Llm__Providers__azure__BaseUrl=https://<resource>.openai.azure.com/openai/v1/
Llm__Providers__azure__ApiKey=<secret>
Llm__Tasks__gist__Provider=azure
Llm__Tasks__gist__Model=<deployment name>

# A Claude deployment on the same resource
Llm__Providers__azureclaude__Type=anthropic
Llm__Providers__azureclaude__BaseUrl=https://<resource>.services.ai.azure.com/anthropic
Llm__Providers__azureclaude__ApiKey=<secret>
```

Set `StructuredOutput=prompt` for models that do not support JSON-schema output. Azure
does not report a cost, so call records have no `ReportedCost`.

### Example: Claude on Amazon Bedrock

Bedrock serves Anthropic's Messages API, so it needs no special provider type either. Use an Amazon Bedrock API key; signing
with AWS credentials (SigV4, IAM roles) is not supported yet. The key needs permission to call the model, and a short-term key
expires after at most 12 hours.

```text
Llm__Providers__bedrock__Type=anthropic
Llm__Providers__bedrock__BaseUrl=https://bedrock-runtime.<region>.amazonaws.com/anthropic
Llm__Providers__bedrock__ApiKey=<secret>
Llm__Tasks__gist__Provider=bedrock
Llm__Tasks__gist__Model=global.anthropic.<model>
```

Bedrock has a second endpoint, `https://bedrock-mantle.<region>.api.aws/anthropic`, where model names have the prefix
`anthropic.` without `global.`. An account may be offered different models on each; "model does not exist" (404) on one is a
reason to try the other.

## YouTube

| Key | Required | Default | Notes |
|---|---|---|---|
| `YouTube:YtDlpPath` | no | `/usr/local/bin/yt-dlp` | |
| `YouTube:TimeoutSeconds` | no | `60` | Per `yt-dlp` invocation |

## Swarm secret mapping example

```yaml
secrets:
  - source: winnow_llm_main_key
    target: Llm__Providers__main__ApiKey
  - source: winnow_oidc_client_secret
    target: Auth__Oidc__ClientSecret
  - source: winnow_session_key
    target: DataProtection__Key
  - source: winnow_db_connection        # postgres only
    target: Database__ConnectionString
```
