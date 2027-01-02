# Deployment

Winnow is one container. It listens on plain HTTP on port 8080, keeps its data in `/data`, and takes all its settings
from environment variables and secret files ([configuration](./configuration.md)). Everything below except the image uses placeholder
names; replace them with your own.

## In short

You need a Docker Swarm (`docker swarm init` makes one of a single machine) with an amd64 node. The image is public, so no registry
login is needed and nothing has to be built.

1. Copy [`deploy/stack.yml`](../deploy/stack.yml) and [choose the image](#choosing-an-image) in it.
2. Choose [how it is protected](#choose-how-it-is-protected), the [database](#database-sqlite-or-postgresql) and the
   [language model](#choosing-a-language-model), and create the [secrets](#secrets).
3. `docker stack deploy -c stack.yml winnow`, then `docker service ps winnow_winnow`. It becomes healthy within a minute.

## Choosing an image

| Image | What it is | Changes |
|---|---|---|
| `ghcr.io/j-c/winnow:latest` | the newest version | with every version |
| `ghcr.io/j-c/winnow:dev` | the newest build of `main`, with the newest `yt-dlp` that is at least 3 days old | with every change |
| `ghcr.io/j-c/winnow:sha-<commit>` | the build of one commit | never |
| `ghcr.io/j-c/winnow:<version>`, such as `v1.2.3` | a version | never |

Versions are named as in Git, with the `v`. Only `0.1.0` and `0.2.1` were published without it, and those names stay. A version that is not
finished, such as `v1.2.3-rc.1`, never becomes `latest`.

**Until 2027-01-02 `latest` was the newest build.** That is `dev` now. Going from `dev` to `latest` can put an older Winnow on your data: see
[going back](#going-back).

Pin a commit or a version, so that your Swarm runs what you chose until you choose again. A digest
(`ghcr.io/j-c/winnow@sha256:...`) also works. A version keeps the `yt-dlp` it was made with. A newer `yt-dlp` arrives as a new
commit build and in `dev`, and in `latest` only with the next version. If videos fail because YouTube changed something, `dev` may work already.

Every image has `yt-dlp` inside, and it runs with access to Winnow's secrets and data, so a bad `yt-dlp` release could read them. A new
release goes into an image only once it is 3 days old, which gives the `yt-dlp` project time to find and withdraw a bad one, and a pinned
image changes only when you choose. See [`yt-dlp` updates](./releasing.md#yt-dlp-updates).

All builds are on the project's package page on GitHub. To see which commit and which `yt-dlp` an image holds, for example to find the tag to
pin for the current `dev`:

```bash
docker buildx imagetools inspect ghcr.io/j-c/winnow:dev --format '{{json .Image.Config.Labels}}'
```

`org.opencontainers.image.revision` is the commit and `io.github.yt-dlp.version` the `yt-dlp` version. For `latest`,
`org.opencontainers.image.version` is the version.

Which Winnow is running stands at the end of its settings: "Winnow v1.2.3" for a version and `latest`, and "Winnow, build 1a2b3c4" with the start of the
commit for `dev` and `sha-<commit>`.

## Choose how it is protected

`Auth:Mode` has no default, so the app will not start until you choose:

| Mode | Use it when |
|---|---|
| `none` | Something in front already protects it (a VPN, a proxy with its own login). The app logs a warning at startup. |
| `forms` | One username and password, checked by Winnow. Five attempts per 15 minutes per client. |
| `oidc` | You have an OpenID Connect identity provider. Only the one identity you name gets in. |

### Forms

```bash
docker run --rm -it ghcr.io/j-c/winnow hash-password | docker secret create winnow_forms_password_hash -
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
docker run --rm ghcr.io/j-c/winnow generate-key | docker secret create winnow_session_key -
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

`InputTokenLimit` decides when a long transcript is split into sections. An optional `section-summary` task can use a smaller
model for the sections. An optional `verdict` task can use another model for the suggestion, which is made from the finished gist and never
from the captions. Models judge differently: read a few suggestions after a change. An optional `tags` task can use another model for the tags.
It has 30 seconds for each gist; a gist that gets none in that time is finished without tags.

**What is sent to the model:** the captions and the video's public details for the gist. For a suggestion, the finished gist, the description of
what is worth your time, and a short line about each of your ratings that is used: your verdict and reasons, up to 100 characters of your own
words, whether you watched it, what had been suggested, the channel, the length, the share of filler, and the start of the TL;DR. This goes only to
the provider of the `verdict` task. For the tags, the title, the TL;DR and the key points of the gist, and up to 300 tags of your other gists, so
that one subject gets one tag. Together these tags show what you are interested in. They go only to the provider of the `tags` task. None of it is
written to the log. Winnow shows no cost estimates; if your provider or proxy reports a cost, it is stored with the usage record.

## Playing videos, and what YouTube learns

Winnow plays videos with YouTube's own player, which stands in a frame on the page.

- **Until you play something**, opening a gist loads only the video's picture from YouTube's server for pictures. The first press on "Play video" or on
  a time connects your browser to YouTube. YouTube then sees your address on the network, the video, and the name of the server that Winnow runs on, but
  not which gist is open. Winnow uses the address of YouTube that stores less about the viewer, `www.youtube-nocookie.com`. When this was
  tried in December 2026, YouTube did not recognise there who was signed in.
- [YouTube's terms of service](https://www.youtube.com/t/terms) hold for whoever plays a video.
- **How Winnow controls the player.** With messages to the frame, so that none of YouTube's code runs in Winnow's page, where it could read your gists
  and ratings. YouTube does not document these messages, and its policies for developers do not allow undocumented interfaces without permission. If you
  do not want that, use "Watch on YouTube", which is always there.
- **A video that YouTube does not play on other pages** opens on YouTube, as every video did before.
- **In Safari** the first video needs one more press, in the player itself. So does the first one after a reload, or after the page Settings.

A video counts as watched when it has played for more than 3 seconds; `Winnow__WatchedAfterSeconds` changes that number. Winnow does not store how
much of a video you have played, or when.

## Adding videos straight from YouTube

**Settings → Integrations** has the steps for both ways, under "Adding videos". Neither has a setting.

| | Browser button "Add to Winnow" | Share menu of an Android phone |
|---|---|---|
| Works in | Edge and Chrome on a computer, version 127 or newer | Chrome on Android. Edge installs Winnow too, but then it is not in the share menu. Not on an iPhone or iPad |
| Needs | A download from your Winnow, and the browser's "Developer mode" | Winnow at an address with HTTPS and a certificate that the phone trusts |
| Winnow has to be | reachable from that computer, also over plain HTTP | reachable from the phone at the moment of sharing. What is shared without a connection is not kept |

- **The browser button** brings the address that you downloaded it from, and you can enter another one. It uses one address only, and only once you
  allow it. It has no access to YouTube or other websites. It uses the session that you have in that browser, and keeps nothing but the address. When
  you are not signed in, it leads to the sign-in and the video is added after it.
- **An update of Winnow can bring a newer button.** The browser does not fetch it by itself: download it again, unpack it over the same folder, and
  press the reload arrow on the page for extensions. It keeps the address.
- **What Google learns.** When Winnow is installed on a phone, Chrome has Google's server build the app. Google gets Winnow's address, its name and
  icon, and that it is in the share menu, but not what you share. If Google must not know the address, do not install Winnow.
- **A proxy with its own login** in front of Winnow gets the request first when you are not signed in there. The button then says that something other
  than Winnow answered, and "Open Winnow" leads to that login. After it, Winnow shows the link and asks for one press. On the phone such a login can
  lose what was shared. Winnow then says that nothing arrived: share the video again.
- **In the proxy's logs**, the link of a video can stand in an address when it was added while you were signed out (`/login?returnUrl=…` and
  `/add?url=…`). Otherwise it is only in the body of the request, which proxies normally do not log.
- **A website cannot add anything.** When a link comes from somewhere else, Winnow shows it and adds it only when you press "Get gist". For that it
  looks at the browser's header `Sec-Fetch-Site`, so a proxy has to leave that as it is. Without it, Winnow asks each time.

## What is kept when you delete a gist

A gist that you have not rated is deleted with its captions. A gist that you have rated disappears from the library too, but your rating is kept
with everything it was given on: title and link, channel, length, the gist, its captions and the suggestions. Its tags are deleted. The question
before deleting says so and has a checkbox to forget the rating as well; then everything is deleted. If you submit the video again, the new gist takes
over your rating, and what was left of the old one is deleted.

## Your taste: read, export and reset

The page **Settings** (the gear at the top) has, under **System**, the description that suggestions are made with and the export, and under
**Ratings** all your ratings. A change counts from the next suggestion on, without a restart.

- **Export** is one JSON file with the description and every rating, with the gist and the suggestions it was given on. For
  deleted gists it has the captions too, so the file can be large. Winnow cannot import it.
- **Back to the default** deletes the description you wrote, everywhere it was kept. **Forget all ratings** deletes the ratings and what was kept
  of deleted gists. Neither touches the gists in your library, nor each other. Copies in your backups and exports stay.
- An update can bring a better default description. You get it if you never changed yours. If you did, yours stays, and the page says that there is
  a new one to read.

### Does it help?

**Settings → Check** judges every gist you rated twice: with the default description and no ratings, and with your description and your other
ratings (never the rating of the gist itself). It shows how often each agrees with you, and where yours still differs. With fewer than 10 ratings the
numbers say nothing yet.

- It takes two model calls for each rated gist. For gists made by v0.1.0 it first writes the list of what watching adds, which reads the captions
  once more; that list is kept. The page says how many calls it will be before you start, and how many tokens it took afterwards.
- It makes one call at a time beside the normal work, goes on when you close the page, and can be stopped. If Winnow restarts, it is not resumed:
  start it again.
- It changes no suggestion and no rating. The last result is kept until the next one, or until you forget all ratings.

## Behind a reverse proxy

Winnow needs nothing from a proxy except to pass requests on. To let it see the real address and HTTPS, tell it which proxies to
trust, otherwise `X-Forwarded-*` headers are ignored:

- `Network__TrustedNetworks__0=10.0.0.0/8` (the network the proxy connects from), or `Network__TrustedProxies__0=<address>`
- `Winnow__PublicBaseUrl=https://winnow.example.com`. It sets the `Secure` flag on cookies and the sign-in callback address.

`/api/v1/events` is a long-lived stream that the browser holds open to receive changes as they happen. Do not buffer it, and set idle timeouts
longer than `Winnow__EventHeartbeatSeconds` (15 seconds by default). A [Traefik example](../deploy/examples/traefik/README.md) is
included; it is one option among many.

**For the player** the proxy has to leave Winnow's headers as they are. Winnow sends its own content security policy, which allows YouTube's player.
Videos do not play in Winnow if the proxy adds

- a `Content-Security-Policy` of its own without `frame-src https://www.youtube-nocookie.com`,
- a `Permissions-Policy` that forbids `autoplay` or `fullscreen`, or
- a `Cross-Origin-Embedder-Policy`.

Without a proxy, publish the port (`ports: ["8080:8080"]`) and use `http://` addresses. Everything including sign-in works over
plain HTTP.

## Health and logs

`GET /healthz` needs no sign-in and returns only `{"status":"healthy"}` (or 503 when the database is unreachable). The image uses
it as its Docker health check. Logs are one JSON object per line on standard output; they do not contain secrets, captions or model answers.
At startup the log names the `yt-dlp` version and where the session key came from. What you search for is never in the log.

For the search, Winnow keeps the words of all gists in memory: at most about 25 MB for 2,000 gists. It reads them again after each start, in the
background, which takes a few seconds with slow storage. Nothing about the search is stored in the database.

## Updating

1. Choose the new image and put it in the `image:` line of your stack file. Keep a note of the old one.
2. Back up the data (below) if you may want to go back.
3. `docker stack deploy -c stack.yml winnow`. Items still processing resume afterwards without being submitted again.

**From v0.1.0 to a later version:** make the backup, because the older image does not run on the updated database. If your stack sets
`Llm__Tasks__gist__MaxOutputTokens`, raise it to at least `4000` or remove it. Gists you have keep their suggestion. "Suggest again" on one of
them first reads its captions once more to see what watching adds, which takes about as long as a new gist.

**From v0.2.1 to v0.3.0 or later:** the web interface is new, with the same functions. The database does not change, so the older image still runs
on it. What is different:

- The browser needs JavaScript. Any current Chrome, Edge, Firefox or Safari works.
- **Check your proxy.** Live changes come from `/api/v1/events`; the address `/events` is gone. If your proxy has a rule for `/events`, such as no
  buffering or a longer timeout, change the address in it.
- The export is at `/api/v1/taste/export`; the address `/taste/export` is gone.
- A tap on a verdict or a ready-made reason is saved at once, as before. What you type is saved only with **Save**, and Winnow asks before you
  leave text that is not saved.
- Bookmarks of gists, also of a moment in a transcript, still work. If a page looks wrong right after the update, load it again.

**From v0.3.1 to a later version:** the page **Taste** is now **Settings**, at `/settings`; the address `/taste` is gone. A rating has the verdict and
the ready-made reasons, and no field for your own words or button for "I watched it". Words that you saved stay with their rating and still count.
Opening a video from Winnow still marks it as watched.

**From v0.4.0 to a later version:** make the backup, because the database changes. New gists have tags, beside the verdict under the title. Older ones
get them with **Reprocess** in the menu (three dots) of a gist, at the end of the gist in v0.5.0. It makes the whole gist again with the model you use
now, from the captions that Winnow kept. It uses the model like a new submission and does not contact YouTube. The old gist stays until the new one is
there, and your rating stays in any case. Nothing is made again by itself. Tags are in English, also when `Winnow__GistLanguage` is another language.
"Best for" is in the part that opens with the verdict.

**From v0.5.0 to a later version:** videos play in Winnow. The database does not change, so the older image still runs on it. What is different:

- "Play video" and every time in a gist play the video in Winnow. The middle button, Ctrl or Cmd, and the browser's own menu open YouTube as before, and
  so does "Watch on YouTube".
- **Check your proxy** if it adds security headers: see [behind a reverse proxy](#behind-a-reverse-proxy).

**From v0.7.0 to a later version:** videos can be added [straight from YouTube](#adding-videos-straight-from-youtube). Nothing has to be changed for it, and
the database stays the same, so the older image still runs on it.

A stack that uses `latest` or `dev` gets the image that this name has when you deploy; it does not update by itself.

### Going back

Put the old image back in the stack file and deploy again. For a quick way back, `docker service rollback winnow_winnow` returns to what ran
before the last update; correct the stack file too, or the next deploy brings the newer image back.

**Your data.** Winnow updates its database when a newer image starts, and does not undo that. An older image usually runs on it, but may
fail if the newer one changed the tables. Then restore the backup from before the update; gists made since are lost.

### Backing up and restoring

SQLite, on the node that holds the volume:

```bash
docker service scale winnow_winnow=0
docker run --rm -v winnow_winnow-data:/data -v "$PWD:/backup" debian:stable-slim tar czf /backup/winnow-data.tgz -C /data .
docker service scale winnow_winnow=1
```

To restore, stop the service in the same way, then:

```bash
docker run --rm -v winnow_winnow-data:/data -v "$PWD:/backup" debian:stable-slim \
  sh -c 'find /data -mindepth 1 -delete && tar xzf /backup/winnow-data.tgz -C /data'
```

and deploy the older image. The backup holds your session key as well as your library, so keep it private. With PostgreSQL, use `pg_dump`
and `pg_restore` on your server.

## When captions stop downloading

YouTube changes now and then, and an older `yt-dlp` stops working: videos that have captions fail one after another. Update to the
newest image; it usually has a `yt-dlp` that works again. The log names the version at startup.

New `yt-dlp` releases are published after automatic checks, but **those checks do not try YouTube itself**, so a new release can also be the one
that fails. If captions worked before an update and not after it, [go back](#going-back) to the earlier image and report it. How the
maintainer undoes a release is in [releasing](./releasing.md).

## If the image is not public

A fork, or a copy you keep private, needs a login. Create a GitHub token (classic) that has only `read:packages`, then on a manager node:

```bash
printf '%s' '<token>' | docker login ghcr.io -u <github user> --password-stdin
docker stack deploy --with-registry-auth -c stack.yml winnow
```

`--with-registry-auth` passes the login to the nodes that run the service; leave it out and other nodes cannot pull. Docker keeps the
token on the manager in `~/.docker/config.json`.
