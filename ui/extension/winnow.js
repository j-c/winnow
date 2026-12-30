// What the button knows about links, addresses and Winnow. Nothing in here needs the browser's functions for extensions, so it can be tested
// without them. What each state means: specs/008-add-from-youtube/data-model.md, "What became of a try".

const SECONDS = 10
const PROBLEM = 'urn:winnow:problem:'

const watchHosts = ['youtube.com', 'www.youtube.com', 'm.youtube.com', 'music.youtube.com']
const embedHosts = ['youtube-nocookie.com', 'www.youtube-nocookie.com']
const shortHosts = ['youtu.be', 'www.youtu.be']
const idPaths = ['shorts', 'embed', 'live', 'v']

/**
 * The links that get an entry in the right-click menu. A pattern cannot tell whether an ID is one, so {@link videoIn} has the last word.
 */
export const linkPatterns = [
  ...watchHosts.flatMap((host) => [`*://${host}/watch?*v=*`, ...idPaths.map((path) => `*://${host}/${path}/*`)]),
  ...embedHosts.map((host) => `*://${host}/embed/*`),
  ...shortHosts.map((host) => `*://${host}/*`),
]

/**
 * The ID of the video that a link leads to. The same rule as YouTubeVideoId.cs; both are tested with tests/Fixtures/youtube-links.json.
 * @param {string | undefined} link
 * @returns {string | null}
 */
export function videoIn(link) {
  const url = parse(link)
  if (!url) return null
  const [first, second] = url.pathname.split('/').filter((part) => part)
  /** @type {string | null | undefined} */
  let id = null
  if (shortHosts.includes(url.hostname)) id = first
  else if (embedHosts.includes(url.hostname)) id = first === 'embed' ? second : null
  else if (watchHosts.includes(url.hostname)) {
    id = first === 'watch' ? url.searchParams.get('v') : idPaths.includes(first ?? '') ? second : null
  }
  return id && /^[\w-]{11}$/.test(id) ? id : null
}

/** @param {string} id */
export const linkTo = (id) => `https://www.youtube.com/watch?v=${id}`

/**
 * What is kept of an address that was entered, or null when it is none.
 * @param {string} entered
 */
export function addressIn(entered) {
  const url = parse(entered)
  return url && !url.username && !url.password ? url.origin : null
}

/**
 * What the browser is asked for, so that the button may talk to Winnow. It covers every port of that host.
 * @param {string} address
 */
export function permissionFor(address) {
  const { protocol, hostname } = new URL(address)
  return `${protocol}//${hostname}/*`
}

/**
 * @param {string | undefined} text
 * @returns {URL | null}
 */
function parse(text) {
  const trimmed = (text ?? '').trim()
  if (!trimmed || trimmed.length > 2048) return null
  try {
    const url = new URL(trimmed.includes('://') ? trimmed : `https://${trimmed}`)
    if (url.hostname.includes('%')) return null // Chromium takes a few words for a host, and writes their spaces like this
    return url.protocol === 'https:' || url.protocol === 'http:' ? url : null
  } catch {
    return null
  }
}

/**
 * @typedef {{ is: 'ready', token: string | null } | { is: 'sign-in' | 'something-else' | 'unreachable' }} Answer
 *
 * @typedef {'added' | 'there' | 'no-video' | 'not-set-up' | 'sign-in' | 'something-else' | 'unreachable' | 'failed'} State
 *
 * @typedef {object} Outcome
 * @property {State} state
 * @property {string} [address] The Winnow that was asked
 * @property {string} [link] The video, to try it again
 * @property {string} [page] Where the first button of the small window leads
 * @property {number} [status] What Winnow answered, when it failed
 */

/**
 * Asks who is at the address.
 * @param {string} address
 * @param {typeof fetch} [ask]
 * @returns {Promise<Answer>}
 */
export async function look(address, ask = fetch) {
  return (await inTime((signal) => session(address, ask, signal))) ?? { is: 'unreachable' }
}

/**
 * Adds the video that a link leads to. A link to anything else is not sent anywhere (FR-014).
 * @param {string} address
 * @param {string | undefined} link
 * @param {typeof fetch} [ask]
 * @returns {Promise<Outcome>}
 */
export async function add(address, link, ask = fetch) {
  const id = videoIn(link)
  if (!id) return { state: 'no-video' }
  const video = linkTo(id)
  const known = { address, link: video }
  const byHand = `${address}/add?url=${encodeURIComponent(video)}`

  const outcome = await inTime(async (signal) => {
    /** @type {Answer} */
    const answer = await session(address, ask, signal)
    if (answer.is !== 'ready') return { ...known, state: answer.is, page: byHand }

    const { status, body } = await request(ask, `${address}/api/v1/items`, signal, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        ...(answer.token ? { RequestVerificationToken: answer.token } : {}),
      },
      body: JSON.stringify({ url: video }),
    })
    if ((status === 202 || status === 200) && typeof body?.item?.id === 'string') {
      const page = `${address}/items/${encodeURIComponent(body.item.id)}`
      return { ...known, state: /** @type {State} */ (status === 202 ? 'added' : 'there'), page }
    }
    if (body?.type === `${PROBLEM}invalid_url`) return { state: /** @type {State} */ ('no-video') }
    if (status === 401 && isProblem(body)) return { ...known, state: /** @type {State} */ ('sign-in'), page: byHand }
    if (status < 400) return { ...known, state: /** @type {State} */ ('something-else'), page: byHand }
    return { ...known, state: /** @type {State} */ ('failed'), status }
  })
  return outcome ?? { ...known, state: 'unreachable' }
}

/**
 * @param {string} address
 * @param {typeof fetch} ask
 * @param {AbortSignal} signal
 * @returns {Promise<Answer>}
 */
async function session(address, ask, signal) {
  const { status, body } = await request(ask, `${address}/api/v1/session`, signal)
  if (status === 200 && typeof body?.signedIn === 'boolean') {
    return { is: 'ready', token: typeof body.csrfToken === 'string' ? body.csrfToken : null }
  }
  return { is: status === 401 && isProblem(body) ? 'sign-in' : 'something-else' }
}

/** @param {any} body */
const isProblem = (body) => typeof body?.type === 'string' && body.type.startsWith(PROBLEM)

/**
 * A redirect is not followed: it can only lead to the sign-in of something in front of Winnow. It has the status 0.
 * @param {typeof fetch} ask
 * @param {string} address
 * @param {AbortSignal} signal
 * @param {RequestInit} [init]
 * @returns {Promise<{ status: number, body: any }>}
 */
async function request(ask, address, signal, init) {
  const response = await ask(address, {
    ...init,
    credentials: 'include',
    redirect: 'manual',
    cache: 'no-store',
    signal,
  })
  const text = await response.text()
  try {
    return { status: response.status, body: JSON.parse(text) }
  } catch {
    return { status: response.status, body: null }
  }
}

/**
 * Null when there was no answer, or not in time.
 * @template T
 * @param {(signal: AbortSignal) => Promise<T>} work
 * @returns {Promise<T | null>}
 */
async function inTime(work) {
  const giveUp = new AbortController()
  const timer = setTimeout(() => giveUp.abort(), SECONDS * 1000)
  try {
    return await work(giveUp.signal)
  } catch {
    return null
  } finally {
    clearTimeout(timer)
  }
}
