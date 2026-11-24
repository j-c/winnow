# Deployment

Winnow is one container. It listens on plain HTTP on port 8080, keeps its data in `/data`, and takes all its settings
from environment variables and secret files ([configuration](./configuration.md)). Everything below uses placeholder names;
replace them with your own.

## Choose how it is protected

`Auth:Mode` has no default, so the app will not start until you choose:

| Mode | Use it when |
|---|---|
| `none` | Something in front already protects it (a VPN, a proxy with its own login). The app logs a warning at startup. |
| `forms` | One username and password, checked by Winnow. Five attempts per 15 minutes per client. |
| `oidc` | You have an OpenID Connect identity provider. Only the one identity you name gets in. |

### Forms

```bash
docker run --rm -it <image> hash-password | docker secret create winnow_forms_password_hash -
```

Set `Auth__Forms__Username` as an environment variable and map the secret to `Auth__Forms__PasswordHash`.

### OpenID Connect

Register a client at your provider with the redirect address `{Winnow:PublicBaseUrl}/signin-oidc` (any provider that supports
the authorization-code flow with PKCE works; nothing here is specific to one). Then set:

- `Auth__Oidc__Authority`: the issuer address (discovery is read from `/.well-known/openid-configuration`)
- `Auth__Oidc__ClientId`, and the client secret as the secret `Auth__Oidc__ClientSecret`
- `Auth__Oidc__AllowedClaim`: `sub` or `email`, and `Auth__Oidc__AllowedValue`: the one value allowed in
- `Winnow__PublicBaseUrl`: the address people type, for example `https://winnow.example.com`

With `email`, the provider must also report `email_verified` as true. Someone else who signs in at the same provider sees an
"access denied" page and gets no session.

## Database: SQLite or PostgreSQL

| | SQLite (default) | PostgreSQL |
|---|---|---|
| Extra service | none | your own PostgreSQL server |
| Where it can run | the one node that holds the `winnow-data` volume | any Swarm node |
| Stack file | [`deploy/stack.yml`](../deploy/stack.yml) | [`deploy/examples/postgres/stack.yml`](../deploy/examples/postgres/stack.yml) |

**SQLite.** Label the node that will keep the data (`docker node update --label-add winnow-data=true <node>`); the stack pins
the service to it with one replica. Keep the volume on a local disk. If it has to be on NFS or CIFS, set
`Database__SqliteJournalMode=delete`: write-ahead logging does not work reliably on network file systems.

**PostgreSQL.** Set `Database__Provider=postgres` and provide the connection string as the secret `Database__ConnectionString`.
Winnow creates and updates its tables at startup. Also set the `DataProtection__Key` secret (below), or a sign-in made on one
node is refused on another.

## Secrets

Never put a secret in a stack file, an environment variable or an image. Create Swarm secrets and map each to a setting name:

```yaml
secrets:
  - source: winnow_llm_main_key
    target: Llm__Providers__main__ApiKey
```

```bash
printf '%s' '<provider api key>' | docker secret create winnow_llm_main_key -
```

Session key. Sign-ins are protected by a key. Without a `DataProtection__Key` secret Winnow generates one in
`/data/keys` the first time it runs (the log says which). That is fine for one pinned node. To move between nodes, generate
one yourself and give it to every instance:

```bash
docker run --rm <image> generate-key | docker secret create winnow_session_key -
```

## Choosing a language model

Providers are named; tasks refer to them by name. Any OpenAI-compatible endpoint works (a hosted service, a proxy such as
LiteLLM or OpenRouter, or a local server such as Ollama), and so does Anthropic:

```yaml
environment:
  Llm__Providers__main__Type: openai-compatible
  Llm__Providers__main__BaseUrl: https://api.openai.com/v1
  Llm__Tasks__gist__Provider: main
  Llm__Tasks__gist__Model: <model name>
  Llm__Tasks__gist__InputTokenLimit: "100000"
```

`InputTokenLimit` decides when a long transcript is split into sections. An optional `section-summary` task can use a cheaper
model for the sections. Only captions and the video's public details are sent to the model. Winnow shows no cost estimates;
if your provider or proxy reports a cost, it is stored with the usage record.

## Behind a reverse proxy

Winnow needs nothing from a proxy except to pass requests on. To let it see the real address and HTTPS, tell it which proxies to
trust, otherwise `X-Forwarded-*` headers are ignored:

- `Network__TrustedNetworks__0=10.0.0.0/8` (the network the proxy connects from), or `Network__TrustedProxies__0=<address>`
- `Winnow__PublicBaseUrl=https://winnow.example.com`. It sets the `Secure` flag on cookies and the sign-in callback address.

`/events` is a long-lived stream that the browser holds open to receive status changes. Do not buffer it, and set idle timeouts
longer than `Winnow__EventHeartbeatSeconds` (15 seconds by default). A [Traefik example](../deploy/examples/traefik/README.md) is
included; it is one option among many.

Without a proxy, publish the port (`ports: ["8080:8080"]`) and use `http://` addresses. Everything including sign-in works over
plain HTTP.

## Health and logs

`GET /healthz` needs no sign-in and returns only `{"status":"healthy"}` (or 503 when the database is unreachable). The image uses
it as its Docker health check. Logs are one JSON object per line on standard output; they do not contain secrets, captions or model answers.
At startup the log names the `yt-dlp` version and where the session key came from.

## Updating

`yt-dlp` is pinned in the image. When YouTube changes and captions stop downloading, build a new image with a newer
`YTDLP_VERSION` build argument. Update the service with `docker service update --image <image>`: items still processing resume
afterwards without being submitted again.
