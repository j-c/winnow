# Winnow behind Traefik

Traefik is shown as one example. Winnow speaks plain HTTP on port 8080 and works behind any
reverse proxy, or with none (publish the port and use `http://` addresses).

## Settings that matter behind a proxy

| Setting | Why |
|---|---|
| `Winnow__PublicBaseUrl` | The address people use, for example `https://winnow.example.com`. Used for redirects and the OpenID callback, and it makes session cookies `Secure` when it starts with `https://`. |
| `Network__TrustedNetworks__0` (or `Network__TrustedProxies__0`) | The network the proxy reaches Winnow from, for example the overlay network `10.0.0.0/8`. `X-Forwarded-*` headers are honoured only from here; with neither set they are ignored. |

## Playing videos

YouTube's player stands in a frame on Winnow's page. Winnow sends a content security policy that allows it, so
leave its headers as they are. If you use Traefik's `headers` middleware for all your services, make sure that
it does not add these to Winnow's answers:

- a `contentSecurityPolicy` without `frame-src https://www.youtube-nocookie.com`,
- a `permissionsPolicy` that forbids `autoplay` or `fullscreen`,
- `Cross-Origin-Embedder-Policy` among the `customResponseHeaders`.

A `referrerPolicy` does no harm: Winnow asks for the one that YouTube needs in the frame itself.

## The live status stream

`/api/v1/events` is a long-lived Server-Sent Events stream that the browser holds open to get
changes as they happen (up to v0.2.1 it was `/events`). Make sure your proxy:

- does not buffer the response (Winnow sends `X-Accel-Buffering: no`, and the labels in
  [`stack.yml`](./stack.yml) set a short flush interval), and
- has an idle or read timeout longer than `Winnow:EventHeartbeatSeconds` (15 seconds by default),
  because Winnow sends a sign of life that often.

If the stream is cut, the page connects again by itself and then reads everything anew. While that
fails, it says "No connection. Trying again…".
