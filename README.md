# Winnow

Winnow reads a YouTube video's existing captions and tells you what it says, so you can decide whether to watch. Paste a
link and get a short gist: a TL;DR, timestamped key points that link into the video, who it is for, and a suggested verdict
(watch, skim or skip), which you can have made again. Everything is kept in a library you can come back to.

It is built for one person: no accounts, no sharing, your data and your keys on your own server.

## What it does

- **Faithful gists.** Key points are checked against the captions: timestamps are snapped to real captions, quotes are verbatim
  or removed, and a gist that could not cover the whole video says which parts it missed. The transcript is kept so you can check.
- **What watching adds.** Below the key points, the parts of the video that the gist does not carry, each with its time, and whether it
  teaches something or is filler. So you see what you would miss by skipping it.
- **Long videos.** A transcript too long for one model call is split into sections, summarised, and combined.
- **Works while you do something else.** Submit several links; each shows live status. Work survives restarts, temporary
  failures are retried, and a failure says why in plain language.
- **Any model.** OpenAI-compatible endpoints (hosted, Azure / Microsoft Foundry, a proxy like LiteLLM or OpenRouter, or a local
  server) and Anthropic (direct or Claude on Foundry or Amazon Bedrock), chosen in configuration. Only captions and public video details are sent
  to the model.
- **You have the last word.** Agree with a suggestion in one tap, or say what it should have been and why. Your verdict is what you see from
  then on. Opening a video from Winnow marks it as watched. Ratings are kept to learn from, also when you delete the gist, unless you say
  otherwise.
- **Suggestions follow your taste.** Each one takes your earlier ratings into account and says which. Nothing is trained, so it works with every
  model. What a gist says never depends on your taste.
- **Your taste is yours.** One page has the description of what is worth your time, in plain words, and everything you have rated. Rewrite it,
  correct or remove a rating, download it all as one readable file, or start again.
- **See whether it helps.** A check judges everything you rated again, with the default taste and with yours, and shows how often each agrees
  with you.
- **A library.** Newest first with infinite scroll, duplicates detected (the same video in any URL form), delete with confirmation.
- **An HTTP API** with the same abilities as the web UI ([`/openapi/v1.json`](./specs/001-youtube-gist/contracts/openapi.yaml)).
- **Mobile first.** Made for a phone screen; light and dark follow your system.
- **You choose the protection:** none, a username and password, or sign-in through your own OpenID Connect provider.

## Run it locally

You need the .NET 10 SDK and, for real videos, [`yt-dlp`](https://github.com/yt-dlp/yt-dlp) on the path (or set `YouTube__YtDlpPath`).

```bash
cd src/Winnow.Web
dotnet user-secrets set "Llm:Providers:main:ApiKey" "<your key>"
dotnet run -- \
  --Auth:Mode=none \
  --Winnow:DataDirectory=./data \
  --YouTube:YtDlpPath=$(which yt-dlp) \
  --Llm:Providers:main:Type=openai-compatible \
  --Llm:Providers:main:BaseUrl=https://api.openai.com/v1 \
  --Llm:Tasks:gist:Provider=main \
  --Llm:Tasks:gist:Model=<model> \
  --Llm:Tasks:gist:InputTokenLimit=100000
```

Open the address it prints. `Auth:Mode=none` logs a warning: use it only on your own machine or behind something that protects it.

## Run it in a container

The image is published for amd64 at `ghcr.io/j-c/winnow`.

```bash
docker run -p 8080:8080 -v winnow-data:/data \
  -e Auth__Mode=none \
  -e Llm__Providers__main__Type=openai-compatible -e Llm__Providers__main__BaseUrl=https://api.openai.com/v1 \
  -e Llm__Tasks__gist__Provider=main -e Llm__Tasks__gist__Model=<model> -e Llm__Tasks__gist__InputTokenLimit=100000 \
  -v /path/to/secrets:/run/secrets:ro \
  ghcr.io/j-c/winnow:latest
```

The provider key goes in a file named `Llm__Providers__main__ApiKey` in the secrets directory. For Docker Swarm, with SQLite or
PostgreSQL and behind any reverse proxy, and for pinning, updating and going back, see [deployment](./docs/deployment.md) and the stacks in
[`deploy/`](./deploy). To build the image yourself: `IMAGE=winnow scripts/build-image.sh`.

## Configuration

Every setting, its default and which are secrets: [docs/configuration.md](./docs/configuration.md).

## Tests

```bash
dotnet test --solution Winnow.sln          # unit, integration, API and browser tests; no network, no real model
scripts/run-tests.sh                       # the same with the 90% line-coverage floor and a report; nothing may be skipped
scripts/lint.sh                            # formatting, workflow files and shell scripts (needs Docker)
scripts/secret-scan.sh                     # looks for secrets in the whole history (needs Docker)
scripts/container-smoke-test.sh            # builds the image and checks health, non-root, and that secrets stay out of logs
dotnet run --project evals/Winnow.Evals    # on demand: real model on recorded captions (needs a configured provider)
```

The browser tests use Playwright's Chromium; install it once with
`pwsh tests/Winnow.E2E.Tests/bin/Debug/net10.0/playwright.ps1 install chromium` (they skip when it is missing).
The PostgreSQL persistence tests run when `WINNOW_TEST_POSTGRES` holds a connection string to a disposable database;
`scripts/run-tests.sh` shows how to start one.

GitHub runs the same scripts on every pull request and shows a test report on the run's page. After a merge the image is published, and newer
`yt-dlp` releases are adopted automatically once they are 3 days old: see [releasing](./docs/releasing.md).

## How it is built

An ASP.NET Core (.NET 10) app with Razor Pages and htmx; live status over server-sent events; a database-backed work queue
(SQLite by default, PostgreSQL optional). `Winnow.Core` holds the domain and has no dependency on the database, the web or any
model provider. The design is written up in [`specs/001-youtube-gist/`](./specs/001-youtube-gist), and the project's rules in
[`.specify/memory/constitution.md`](./.specify/memory/constitution.md).

## License

See [LICENSE](./LICENSE).

The recorded captions in `tests/Fixtures/youtube` are other people's work, under Creative Commons Attribution: see
[ATTRIBUTION.md](./tests/Fixtures/ATTRIBUTION.md).
