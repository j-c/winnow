# Configuration

Everything is configured with .NET configuration keys, separated by `:` (`Auth:Mode`). In environment
variables and Swarm secret names, write `__` instead (`Auth__Mode`). Later sources win:

1. built-in defaults (the "Default" column)
2. environment variables
3. **secret files** in `/run/secrets/` (the directory is `Winnow:SecretsDirectory`), where each file is named after the
   key with `__` and holds the value.

Startup fails with a message naming the setting if a required value is missing or invalid. Secret values are never
logged. All example values are placeholders.

## General

| Key | Required | Default | Notes |
|---|---|---|---|
| `Winnow:PublicBaseUrl` | when `oidc` | — | e.g. `https://winnow.example.com`. Used for redirects and callbacks, and to set `Secure` cookies |
| `Winnow:DataDirectory` | no | `/data` | SQLite DB, and the `keys/` directory when no `DataProtection:Key` secret is set |
| `Winnow:GistLanguage` | no | `en` | BCP-47; one language for all gists |
| `Winnow:Workers` | no | `2` | Concurrent processing workers |
| `Winnow:TimestampToleranceSeconds` | no | `15` | Snap tolerance for key points |
| `Winnow:MinimumSpokenWords` | no | `20` | Fewer spoken words than this (sound tags like `[Music]` don't count) fails the item as `insufficient_speech` |
| `Winnow:SecretsDirectory` | no | `/run/secrets` | Where secret files are read from (mainly for tests and local runs) |
| `Winnow:LeaseMinutes` | no | `15` | How long a worker owns an item before another may take it over |
| `Winnow:RatingLimit` | no | `30` | The most ratings a suggestion is given, 1 to 100. Beyond it: those of the same channel first, then those of videos between half and twice as long, then the newest |
| `Winnow:EventHeartbeatSeconds` | no | `15` | How often the stream of live changes, `/api/v1/events`, sends a sign of life. A page that heard nothing for two and a half times as long connects again |
| `Winnow:WatchedAfterSeconds` | no | `3` | A video that has played in Winnow for more than this many seconds is marked as watched. 0 to 3600 |

## Database

| Key | Required | Default | Notes |
|---|---|---|---|
| `Database:Provider` | no | `sqlite` | `sqlite` or `postgres` |
| `Database:SqliteJournalMode` | no | `wal` | `wal` for local disks; `delete` for NFS/CIFS shared volumes |
| `Database:ConnectionString` | when `postgres` | — | **Secret.** e.g. `Host=db.example.internal;Database=winnow;Username=winnow;Password=…` |

To run on **any swarm node**, use `postgres` **and** set the `DataProtection:Key` secret.
With `sqlite`, pin the service to the node holding the volume.

## Network

| Key | Required | Default | Notes |
|---|---|---|---|
| `Network:TrustedProxies` | no | empty | IP addresses allowed to set `X-Forwarded-*` |
| `Network:TrustedNetworks` | no | empty | CIDRs, e.g. a Swarm overlay network `10.0.0.0/8` |

If both are empty, forwarded headers are ignored.

## Authentication

| Key | Required | Default | Notes |
|---|---|---|---|
| `Auth:Mode` | **yes** | — | `none`, `forms` or `oidc`. No default |
| `Auth:SessionLifetime` | no | `30.00:00:00` | Sliding |
| `Auth:Forms:Username` | when `forms` | — | |
| `Auth:Forms:PasswordHash` | when `forms` | — | **Secret.** Generate with `docker run --rm -it ghcr.io/j-c/winnow hash-password` |
| `Auth:Oidc:Authority` | when `oidc` | — | Issuer URL; discovery at `/.well-known/openid-configuration` |
| `Auth:Oidc:ClientId` | when `oidc` | — | |
| `Auth:Oidc:ClientSecret` | when `oidc` | — | **Secret** |
| `Auth:Oidc:Scopes` | no | `openid profile email` | |
| `Auth:Oidc:AllowedClaim` | when `oidc` | — | `sub` or `email` |
| `Auth:Oidc:AllowedValue` | when `oidc` | — | The single identity allowed in |
| `Auth:Oidc:CallbackPath` | no | `/signin-oidc` | Register `{PublicBaseUrl}/signin-oidc` at the IdP |
| `DataProtection:Key` | no | — | **Secret.** Base64 256-bit key; generate with `docker run --rm ghcr.io/j-c/winnow generate-key`. If set, sessions are valid on any node. If absent, a key is generated in `{DataDirectory}/keys` |

## LLM providers and tasks

Providers are named (any name). Tasks refer to providers by name.

| Key | Required | Notes |
|---|---|---|
| `Llm:Providers:{name}:Type` | yes | `openai-compatible` or `anthropic` |
| `Llm:Providers:{name}:BaseUrl` | for `openai-compatible` | e.g. `https://api.openai.com/v1`, Azure `https://{resource}.openai.azure.com/openai/v1/`, a LiteLLM or OpenRouter URL, or a local Ollama `http://ollama:11434/v1`. For `anthropic`, optional: defaults to `https://api.anthropic.com`; Claude on Azure is `https://{resource}.services.ai.azure.com/anthropic`, and on Amazon Bedrock `https://bedrock-runtime.{region}.amazonaws.com/anthropic` |
| `Llm:Providers:{name}:ApiKey` | usually | **Secret.** May be omitted for keyless local endpoints |
| `Llm:Providers:{name}:TimeoutSeconds` | no | Default `120` |
| `Llm:Tasks:gist:Provider` | yes | Provider name |
| `Llm:Tasks:gist:Model` | yes | Model identifier as the provider expects it (on Azure, the deployment name) |
| `Llm:Tasks:gist:InputTokenLimit` | yes | Used for sectioning |
| `Llm:Tasks:gist:MaxOutputTokens` | no | Default `4000`. A gist with what watching adds needs up to about 2,000; a lower limit cuts it off and fails |
| `Llm:Tasks:gist:StructuredOutput` | no | `native` (default) or `prompt` |
| `Llm:Tasks:section-summary:*` | no | Same keys as above; falls back to `gist` |
| `Llm:Tasks:verdict:*` | no | The suggestion (watch, skim or skip), made from the finished gist, the taste description and the ratings. Same keys; falls back to `gist` |
| `Llm:Tasks:tags:*` | no | The tags of a gist, made from the finished gist and the tags that the library has. Always English, whatever `Winnow:GistLanguage` is. Same keys; falls back to `gist`. A model that needs more than 30 seconds gives none, and the gist is there all the same |
| `Llm:Tasks:additions:*` | no | What watching adds, for gists made with v0.1.0, when a new suggestion is asked for. Same keys; falls back to `gist` |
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


## Helper commands

Run these with the image before you configure the app. They need no configuration.

```bash
docker run --rm -it ghcr.io/j-c/winnow hash-password   # asks twice, prints the value for Auth__Forms__PasswordHash
docker run --rm ghcr.io/j-c/winnow generate-key        # prints a value for DataProtection__Key
```

Pipe either into `docker secret create <name> -` so the value never lands in a file or in shell history.

## Settings that need other settings

- `Auth:Mode=forms` needs `Auth:Forms:Username` and `Auth:Forms:PasswordHash`.
- `Auth:Mode=oidc` needs every `Auth:Oidc:*` setting marked "when `oidc`" and `Winnow:PublicBaseUrl`.
- `Database:Provider=postgres` needs `Database:ConnectionString`. To run on any Swarm node also set `DataProtection:Key`.
- Each `Llm:Tasks:{task}:Provider` must name a provider under `Llm:Providers`.
