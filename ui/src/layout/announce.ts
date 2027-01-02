import { nextTick, ref } from 'vue'

/*
 * What a screen reader is told, and where the focus goes when a page has changed (contracts/ui.md, "Keyboard and screen readers").
 * Failures of something the owner just did have `role="alert"` where they stand.
 */

/** What is read out next, without interrupting. App.vue shows it to screen readers only. */
export const announcement = ref('')
const waiting = new Set<string>()

/** Says something as soon as the screen reader has a pause. What changes together is said together, and only once. */
export function announce(text: string): void {
    if (waiting.size === 0) setTimeout(say, 100)
    waiting.add(text)
}

async function say() {
    announcement.value = '' // the same words again are a change too
    await nextTick()
    announcement.value = [...waiting].join(' ')
    waiting.clear()
}

let isNew = false

/** Another page was opened. Its heading may come later, together with its data. */
export async function pageOpened(): Promise<void> {
    isNew = true
    await nextTick()
    headingIsThere()
}

/**
 * Puts the focus on the heading of a new page. In a list beside it, of gists or of the groups of the settings, the focus stays, for the
 * next choice, and the heading is said.
 */
export function headingIsThere(): void {
    const heading = document.querySelector<HTMLElement>('#content h1')
    if (!isNew || !heading) return
    isNew = false
    const focused = document.activeElement
    const staysInList =
        focused?.closest('.list-column[role=navigation], .settings-nav') && focused.getClientRects().length > 0
    if (staysInList) announce(heading.textContent.trim())
    else heading.focus({ preventScroll: true })
}
