// The small window: says what became of a video (contracts/browser-button.md, "The small window").

const said = /** @type {HTMLElement} */ (document.getElementById('said'))
const buttons = /** @type {HTMLElement} */ (document.getElementById('buttons'))

/** The connection to the background script. The browser ends it when it stops that script. @type {chrome.runtime.Port | null} */
let background = null

/** Says something to the background script, which a new connection starts again. @param {{ page?: string, again?: string, seen?: number }} message */
function say(message) {
  if (!background) {
    background = chrome.runtime.connect()
    background.onMessage.addListener(show)
    background.onDisconnect.addListener(() => (background = null))
  }
  background.postMessage(message)
}

/** @param {import('./winnow.js').Outcome} outcome */
function words({ state, address, status }) {
  switch (state) {
    case 'added':
      return 'Added to Winnow.'
    case 'there':
      return 'Already in Winnow.'
    case 'no-video':
      return 'There is no YouTube video here.'
    case 'sign-in':
      return 'Not added yet. Sign in to Winnow, and it will be.'
    case 'something-else':
      return `Not added. Something other than Winnow answered at ${address}, perhaps a sign-in in front of it.`
    case 'unreachable':
      return `Not added. Winnow cannot be reached at ${address}.`
    case 'failed':
      return `Not added. Winnow answered with an error (${status}).`
    default:
      return ''
  }
}

/** @param {import('./winnow.js').Outcome} outcome */
function choices({ state, link, page }) {
  const lead = { name: 'Open', press: () => leave(() => chrome.tabs.create({ url: page })) }
  const again = { name: 'Try again', press: () => tryAgain(link) }
  switch (state) {
    case 'added':
    case 'there':
      return [lead]
    case 'sign-in':
      return [{ ...lead, name: 'Sign in' }]
    case 'something-else':
      return [{ ...lead, name: 'Open Winnow' }]
    case 'unreachable':
      return [again, { name: 'Change the address', press: () => leave(() => chrome.runtime.openOptionsPage()) }]
    case 'failed':
      return [again]
    default:
      return []
  }
}

/** @param {() => Promise<unknown>} to */
async function leave(to) {
  await to()
  window.close()
}

/** @param {string | undefined} link */
function tryAgain(link) {
  said.textContent = 'Adding…'
  buttons.hidden = true
  say({ again: link })
}

/** @param {import('./background.js').Told} told */
function show({ n, outcome }) {
  say({ seen: n })
  if (outcome.state === 'not-set-up') {
    void leave(() => chrome.runtime.openOptionsPage())
    return
  }

  said.textContent = words(outcome)
  buttons.replaceChildren(
    ...choices(outcome).map(({ name, press }) => {
      const button = document.createElement('button')
      button.textContent = name
      button.addEventListener('click', press)
      return button
    }),
  )
  buttons.hidden = !buttons.firstChild
  buttons.querySelector('button')?.focus()
}

// The browser tells the address of the open page only because the button was pressed (activeTab).
const [tab] = await chrome.tabs.query({ active: true, currentWindow: true })
say({ page: tab?.url })

export {} // it is a module, which is why it can wait above
