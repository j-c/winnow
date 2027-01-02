# Winnow

Winnow reads a YouTube video's existing captions and tells you what it says, so you can decide whether to watch. Paste a
link and get a short gist: a suggested verdict (watch, skim or skip), tags for its subjects, a TL;DR, and timestamped key points
that play the video from there. Everything is kept in a library you can come back to.

It is built for one person: no accounts, no sharing, your data and your keys on your own server.

## What it does

- **Faithful gists.** Key points are checked against the captions: timestamps are snapped to real captions, quotes are verbatim
  or removed, and a gist that could not cover the whole video says which parts it missed. The transcript is kept so you can check.
- **Plays beside the gist.** Press the time of a key point, and the video plays from there in Winnow. The key point that is playing is highlighted,
  and so is the line of the transcript. Both follow along until you scroll away. On a phone the player stays at the top while you read. It is
  YouTube's own player, loaded only once you press play ([what YouTube learns](./docs/deployment.md#playing-videos-and-what-youtube-learns)).
- **Only the parts worth your time.** When a video is one to skim, a second button plays just the marked points, one after the other, and says how
  long they take. You can switch to the whole video and back at any time, or go to the next one. A strip under the video shows where they are.
- **Straight from YouTube.** On a computer, a button for Edge and Chrome adds a video from YouTube's right-click menu, or the one you are watching. On an
  Android phone, Winnow can be installed from Chrome and is then in the share menu of the YouTube app. "Settings" has both, with the steps
  ([what each needs](./docs/deployment.md#adding-videos-straight-from-youtube)).
- **How it was made.** "About this gist", closed at first, has the dates, the models, what the suggestion was based on, and what watching adds: the
  parts of the video that the gist does not carry, and whether each teaches something or is filler. Those worth jumping to stand among the key points.
- **Tags.** Each gist gets up to five for its subjects, from the particular to the general. A subject that your library already knows keeps its
  tag.
- **Make a gist again.** After a change of model, or for a gist from before there were tags: "Reprocess" in its menu makes it again from the captions
  that were kept. The old one stays until then, and so does your rating.
- **Long videos.** A transcript too long for one model call is split into sections, summarised, and combined.
- **Works while you do something else.** Submit several links; each shows live status. Work survives restarts, temporary
  failures are retried, and a failure says why in plain language.
- **Any model.** OpenAI-compatible endpoints (hosted, Azure / Microsoft Foundry, a proxy like LiteLLM or OpenRouter, or a local
  server) and Anthropic (direct or Claude on Foundry or Amazon Bedrock), chosen in configuration. Only captions and public video details are sent
  to the model.
- **You have the last word.** Agree with a suggestion, or say what it should have been and why. Your verdict is what you see from
  then on. Playing a video, or opening it on YouTube, marks it as watched. Ratings are kept to learn from, also when you delete the gist, unless you say
  otherwise.
- **Suggestions follow your taste.** Each one takes your earlier ratings into account and says which. Nothing is trained, so it works with every
  model. What a gist says never depends on your taste.
- **Your taste is yours.** The settings have the description of what is worth your time, in plain words, and everything you have rated. Rewrite it,
  correct or remove a rating, download it all as one readable file, or start again.
- **See whether it helps.** A check judges everything you rated again, with the default taste and with yours, and shows how often each agrees
  with you.
- **A library.** Newest first with infinite scroll, duplicates detected (the same video in any URL form), delete with confirmation.
- **Find a gist again.** Type a word, choose a verdict, choose tags, or all of it together, and the list gets shorter while you type. Titles, channels,
  tags and the text of the gists are searched, but not the transcripts. "bbc" finds "B.B.C.", "creme" finds "Crème", and the beginning of a word is
  enough. A mistyped word finds what is spelt similarly, and Winnow says that it is only similar. When a title does not show your word, a line under
  it does.
- **Fits your screen.** One page at a time on a phone; on a tablet the gist with its transcript beside it, on a large screen the library too, so
  you go from one gist to the next without losing your place. Works with keyboard and screen reader; light and dark follow your system.
- **An HTTP API** that can do everything the web interface can, which itself uses nothing else
  ([`openapi.yaml`](./specs/001-youtube-gist/contracts/openapi.yaml), served at `/openapi/v1.json`).
- **You choose the protection:** none, a username and password, or sign-in through your own OpenID Connect provider.

## Run it locally

You need the .NET 10 SDK, Node 26 (only to build the web interface) and, for real videos, [`yt-dlp`](https://github.com/yt-dlp/yt-dlp) on the
path (or set `YouTube__YtDlpPath`).

```bash
scripts/build-ui.sh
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

Open the address it prints, in a current browser with JavaScript on. `Auth:Mode=none` logs a warning: use it only on your own machine or behind
something that protects it.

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

While you work on a change, run this one command:

```bash
scripts/run-tests.sh quick
```

It builds everything, then runs every test side by side: unit, integration, API, interface, and the browser tests in Chromium. That takes about
5 minutes on 4 processor cores. It leaves out Firefox, WebKit and the coverage floor, which GitHub checks on every pull request. It needs
`WINNOW_TEST_POSTGRES` and Chromium, both described below. `WINNOW_BROWSERS=webkit scripts/run-tests.sh quick` uses another browser.

Everything, and the parts:

```bash
scripts/build-ui.sh                        # first: the browser tests use the built interface
dotnet test --solution Winnow.sln          # unit, integration, API and browser tests; no network, no real model
npm test --prefix ui                       # the logic of the interface, without a browser
scripts/run-tests.sh                       # all of these in all three browsers, with the 90% line-coverage floor; nothing may be skipped
scripts/lint.sh                            # formatting, types, workflow files and shell scripts (needs Docker)
scripts/secret-scan.sh                     # looks for secrets in the whole history (needs Docker)
scripts/container-smoke-test.sh            # builds the image and checks health, non-root, and that secrets stay out of logs
dotnet run --project evals/Winnow.Evals    # on demand: real model on recorded captions (needs a configured provider)
```

The browser tests run in the engines of Chrome, Firefox and Safari. Install them once with
`pwsh tests/Winnow.E2E.Tests/bin/Debug/net10.0/playwright.ps1 install --with-deps chromium firefox webkit` (tests of a missing one are skipped);
`WINNOW_BROWSERS=chromium` chooses fewer.
On GitHub two jobs share the tests in Firefox, the slowest. `FIRST_PART` in `scripts/run-tests.sh` names the test folders of the first job;
the second runs all others, also new ones.
Two browser tests run at a time for each processor core, in the quick check three. A test that measures how long something takes needs `[Theory(DisableParallelization = true)]`,
so that it runs alone.
The PostgreSQL persistence tests run when `WINNOW_TEST_POSTGRES` holds a connection string to a disposable database;
`scripts/run-tests.sh` shows how to start one.

GitHub runs the same scripts on every pull request and shows a test report on the run's page. After a merge the image is published, and newer
`yt-dlp` releases are adopted automatically once they are 3 days old: see [releasing](./docs/releasing.md).

## How it is built

An ASP.NET Core (.NET 10) app with an HTTP API, live changes over server-sent events, and a database-backed work queue (SQLite by default,
PostgreSQL optional). `Winnow.Core` holds the domain and has no dependency on the database, the web or any model provider.

The web interface in `ui/` is a Vue 3 app in TypeScript. It is built into plain files that the app serves, so there is still one container and
nothing else to run. To work on it, start the app and then `npm run dev` in `ui/`, which shows changes at once.

The design is written up in [`specs/`](./specs), first in [`001-youtube-gist`](./specs/001-youtube-gist) and for the interface in
[`004-interface-rearchitecture`](./specs/004-interface-rearchitecture), and the project's rules in
[`.specify/memory/constitution.md`](./.specify/memory/constitution.md).

## License

See [LICENSE](./LICENSE).

The recorded captions in `tests/Fixtures/youtube` are other people's work, under Creative Commons Attribution: see
[ATTRIBUTION.md](./tests/Fixtures/ATTRIBUTION.md).
