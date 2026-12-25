import { shallowRef, watch } from 'vue'
import type { Router } from 'vue-router'
import { drafts } from './drafts'

/** "Leave without saving?", while it is asked. App.vue shows it and gives the answer. */
export const question = shallowRef<((leave: boolean) => void) | null>(null)

/** Asks only when there is text that is not saved, and gives that up when the owner wants to leave (FR-025b). */
export async function mayLeave(): Promise<boolean> {
    question.value?.(false) // only what was wanted last counts
    if (drafts.size === 0) return true
    const leave = await new Promise<boolean>((resolve) => {
        question.value = (answer) => {
            question.value = null
            resolve(answer)
        }
    })
    if (leave) for (const draft of [...drafts]) draft.discard()
    return leave
}

/** Every change of the address asks, except a jump inside the same gist. */
export function askBeforeLeaving(router: Router): void {
    router.beforeEach((to, from) => {
        if (to.path !== from.path) return mayLeave()
        question.value?.(false)
        return true
    })
}

/** Closing and reloading the tab: only the browser can ask then. It is told to only while there is something to lose. */
export function askBeforeClosing(): void {
    const ask = (event: BeforeUnloadEvent) => event.preventDefault()
    watch(
        () => drafts.size > 0,
        (unsaved) =>
            unsaved ? window.addEventListener('beforeunload', ask) : window.removeEventListener('beforeunload', ask),
        { flush: 'sync' },
    )
}
