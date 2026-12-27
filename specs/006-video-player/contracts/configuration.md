# Contract: Configuration

| Key | Required | Default | Notes |
|---|---|---|---|
| `Winnow:WatchedAfterSeconds` | no | `3` | A video that has played in Winnow for more than this many seconds is marked as watched. 0 to 3600 |

Another value stops the start with "Winnow:WatchedAfterSeconds must be from 0 to 3600." The limits of 10 and 4 seconds are fixed.

To be written into `docs/deployment.md`:

- **What YouTube learns.** Opening a gist loads only its picture, as before. The first press on "Play video" or a time connects the browser to YouTube,
  which then sees the owner's address on the network, the video, and the name of the server that Winnow runs on, but not which gist is open. Winnow
  uses YouTube's address that stores less about the viewer, so YouTube does not know a signed-in viewer there. YouTube's terms of service hold for
  whoever plays a video, with a link to them.
- **How Winnow controls the player.** With messages that YouTube does not document, so that none of YouTube's code runs in Winnow's page. YouTube's
  developer policies do not allow undocumented interfaces without permission. Whoever does not want that uses "Watch on YouTube".
- **Behind a proxy.** Winnow sends its own content security policy, which allows YouTube's player. The player does not work if the proxy adds
  - a `Content-Security-Policy` of its own that lacks `frame-src https://www.youtube-nocookie.com`,
  - a `Permissions-Policy` that forbids `autoplay` or `fullscreen`,
  - `Cross-Origin-Embedder-Policy`.
- **Update.** Times play in Winnow now. The middle button, Ctrl or Cmd, and the browser's own menu open YouTube as before. The database does not
  change, so the older image still runs on it.
- In Safari, the first video needs one more press, in the player. So does the first one after a reload, or after Settings, Rating or Check.
