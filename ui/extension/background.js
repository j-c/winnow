// Adds the videos. The small window (popup.js) only shows what came of it, so a video is added also when that window is closed early.
import { add, linkPatterns, permissionFor } from './winnow.js'

/**
 * What became of a try. The number orders them, and tells the small window which one it shows.
 * @typedef {{ n: number, outcome: import('./winnow.js').Outcome }} Told
 */

/** The numbers of the tries that still wait for Winnow. @type {Set<number>} */
const running = new Set()
/** The small window, while it is open. @type {chrome.runtime.Port | null} */
let open = null
/** The number of the try that it shows. */
let shown = 0
let newest = 0

chrome.runtime.onInstalled.addListener(() => {
  chrome.contextMenus.create({
    id: 'add',
    title: 'Add to Winnow',
    contexts: ['link'],
    targetUrlPatterns: linkPatterns,
  })
})

chrome.contextMenus.onClicked.addListener(({ linkUrl }) => {
  start(linkUrl)
  chrome.action.openPopup().catch(() => {}) // then the sign on the icon says it (research R6)
})

chrome.runtime.onConnect.addListener((port) => {
  open = port
  shown = 0
  port.onDisconnect.addListener(() => {
    if (open === port) open = null
    void tell()
  })
  port.onMessage.addListener(async (/** @type {{ page?: string, again?: string, seen?: number }} */ message) => {
    if (message.seen !== undefined) {
      const { seen } = message
      // Older ones that went well need no word any more. One that did not is still told.
      await change((unseen) => unseen.filter(({ n, outcome }) => n !== seen && (n > seen || !isFine(outcome))))
    } else if ('again' in message) {
      start(message.again)
    } else if (running.size === 0 && (await changing.then(unseen)).length === 0) {
      start(message.page) // the button was pressed, and there is nothing to tell from before
    }
    void tell()
  })
})

/** @param {string | undefined} link */
function start(link) {
  const n = (newest = Math.max(Date.now(), newest + 1))
  running.add(n)
  void attempt(link).then(async (outcome) => {
    await change((unseen) => [...unseen, { n, outcome }].sort((a, b) => a.n - b.n))
    running.delete(n)
    void tell()
  })
}

/**
 * @param {string | undefined} link
 * @returns {Promise<import('./winnow.js').Outcome>}
 */
async function attempt(link) {
  const { address } = /** @type {{ address?: string }} */ (await chrome.storage.local.get('address'))
  const allowed = address && (await chrome.permissions.contains({ origins: [permissionFor(address)] }))
  return allowed ? add(address, link) : { state: 'not-set-up' }
}

/**
 * Says the newest in the small window, and never an older one after it: that would look like the answer to the last press. Where there is no
 * window, the icon says that there is something to see.
 */
async function tell() {
  const waiting = await changing.then(unseen)
  const last = waiting.at(-1)
  if (open && last && last.n > shown && !running.has(newest)) {
    shown = last.n
    open.postMessage(last)
  }

  const sign = open || !last ? '' : waiting.every(({ outcome }) => isFine(outcome)) ? '✓' : '!'
  await chrome.action.setBadgeText({ text: sign })
  await chrome.action.setBadgeBackgroundColor({ color: sign === '!' ? '#b0182f' : '#1a1600' })
  await chrome.action.setBadgeTextColor({ color: '#ffffff' })
  await chrome.action.setTitle({
    title: { '': 'Add to Winnow', '✓': 'Added to Winnow', '!': 'Not added to Winnow. Press to see why' }[sign] ?? '',
  })
}

/** @param {import('./winnow.js').Outcome} outcome */
const isFine = ({ state }) => state === 'added' || state === 'there'

// What nobody has seen yet, the oldest first. The browser keeps it in memory only, and beyond the end of this script, which it stops when there
// is nothing to do.

/** @returns {Promise<Told[]>} */
async function unseen() {
  return /** @type {{ unseen: Told[] }} */ (await chrome.storage.session.get({ unseen: [] })).unseen
}

/** @type {Promise<void>} */
let changing = Promise.resolve()

/** One change after the other, so that two at once do not lose one. @param {(unseen: Told[]) => Told[]} to */
function change(to) {
  changing = changing.then(async () => chrome.storage.session.set({ unseen: to(await unseen()) }))
  return changing
}
