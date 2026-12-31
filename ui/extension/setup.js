// The set-up page: takes the address of Winnow (contracts/browser-button.md, "The set-up page").
import home from './home.json' with { type: 'json' }
import { addressIn, look, permissionFor } from './winnow.js'

const form = /** @type {HTMLFormElement} */ (document.getElementById('form'))
const field = /** @type {HTMLInputElement} */ (document.getElementById('address'))
const said = /** @type {HTMLElement} */ (document.getElementById('said'))
const more = /** @type {HTMLElement} */ (document.getElementById('more'))
const toWinnow = /** @type {HTMLAnchorElement} */ (document.getElementById('open'))

/** @returns {Promise<string | undefined>} */
const kept = async () => /** @type {{ address?: string }} */ (await chrome.storage.local.get('address')).address

/** @param {string} words @param {{ failed?: boolean, signInAt?: string }} [how] */
function say(words, { failed = false, signInAt } = {}) {
  said.textContent = words
  said.classList.toggle('error', failed)
  field.setAttribute('aria-invalid', String(failed))
  more.hidden = !signInAt
  if (signInAt) toWinnow.href = signInAt
}

form.addEventListener('submit', async (event) => {
  event.preventDefault()
  const address = addressIn(field.value)
  if (!address) {
    say('That is not an address.', { failed: true })
    return
  }

  // First of all, because the browser only asks right after a press.
  const host = { origins: [permissionFor(address)] }
  if (!(await chrome.permissions.request(host))) {
    say('Without the permission of the browser the button cannot reach Winnow.', { failed: true })
    return
  }

  say('Asking…')
  const before = await kept()
  const isOther = !before || permissionFor(before) !== host.origins[0]
  const answer = await look(address)
  if (answer.is === 'unreachable') {
    if (isOther) await giveBack(host)
    say(`Nothing answers at ${address}.`, { failed: true })
    return
  }

  await chrome.storage.local.set({ address })
  if (before && isOther) await giveBack({ origins: [permissionFor(before)] })
  field.value = address
  if (answer.is === 'ready') say('Winnow answers. You can add videos now.')
  else if (answer.is === 'sign-in') say('Winnow answers. You are not signed in there yet.', { signInAt: address })
  else {
    const words =
      'Something answers there, but it is not Winnow. If a sign-in stands in front of it, sign in there first.'
    say(words, { signInAt: address })
  }
})

/** @param {chrome.permissions.Permissions} permission */
const giveBack = (permission) => chrome.permissions.remove(permission).catch(() => false)

// Winnow writes its own address into home.json when the button is downloaded from it.
const from = /** @type {{ address: string | null }} */ (home).address
const known = (await kept()) ?? addressIn(from ?? '') ?? ''
if (field.value === '') field.value = known // or else somebody has begun to type meanwhile
field.focus()
