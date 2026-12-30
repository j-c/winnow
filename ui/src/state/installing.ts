import { ref, shallowRef } from 'vue'

/*
 * On an Android phone Winnow can be installed as an app, which puts it into the share menu. It never offers that by itself (008, FR-030):
 * Chrome tells the page before it would offer it, and the page stops it and keeps the offer for the button "Install Winnow" in the settings.
 * Elsewhere there is no such share menu, so installing would add nothing, and nothing leads to it.
 */
export const isAndroid = navigator.userAgent.includes('Android')

/** Not in TypeScript's own types, because only Chromium has it. */
export interface Offer extends Event {
    prompt(): Promise<unknown>
    readonly userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>
}

/** What the browser would ask now. It asks once for each of these. */
export const offer = shallowRef<Offer | null>(null)

/** What the owner answered last. */
export const answer = ref<'accepted' | 'dismissed' | null>(null)

/** From the first moment on, because the browser tells it only once, on whatever page that is. */
export function holdBackOffer(): void {
    // Without its description as an app, a browser has no sign for installing in its address bar either.
    if (!isAndroid) document.querySelector('link[rel=manifest]')?.remove()
    addEventListener('beforeinstallprompt', (event) => {
        event.preventDefault()
        offer.value = event as Offer
        answer.value = null
    })
    addEventListener('appinstalled', () => (offer.value = null)) // from the browser's own menu, for example
}

/** Lets the browser ask. It does so only right after a press. */
export async function install(): Promise<void> {
    const kept = offer.value
    if (!kept) return
    let outcome: typeof answer.value = 'dismissed'
    try {
        await kept.prompt()
        outcome = (await kept.userChoice).outcome
    } catch {
        // The browser did not ask.
    }
    if (offer.value && offer.value !== kept) return // it has offered it again already
    offer.value = null
    answer.value = outcome
}
