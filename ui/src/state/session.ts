import { computed, nextTick, ref, watch } from 'vue'
import { api } from '../api/client'
import { live, queryClient } from '../api/queries'
import { drafts } from './drafts'
import { mayLeave } from './leaving'

const hasEnded = computed(() => live.state.value === 'signedOut')

/** Words that are not saved keep the page open after the session has ended (FR-031). */
export const keepsWords = computed(() => hasEnded.value && drafts.size > 0)

/** False on a copy without protection, where there is nothing to sign out of. */
export const canSignOut = ref(false)

/** The page shows nothing any more, so that going back in the browser shows nothing either. */
export const isLeft = ref(false)

export function followSession(): void {
    // Read before it is needed: a tap that opens the YouTube app of a phone leaves no time to ask for the token first.
    const read = () =>
        api.session().then(
            ({ signedIn }) => (canSignOut.value = signedIn),
            () => {}, // whatever needs it asks again, and says what is wrong
        )
    void read()
    watch(live.state, (state) => state === 'connected' && read())

    // With nothing to lose the page is loaded again, and the server leads to the sign-in and back to the same address.
    watch(
        () => hasEnded.value && drafts.size === 0,
        (lead) => {
            // When the owner has just given up the words by going elsewhere, the address is the new one a moment later.
            if (lead) setTimeout(() => location.reload())
        },
    )
}

/** Signing out is a form of the server, because a provider's sign-out leaves this page (research R13). */
export async function signOut(): Promise<void> {
    if (!(await mayLeave())) return
    const { csrfToken } = await api.session()
    live.stop()
    isLeft.value = true
    queryClient.clear()
    await nextTick()
    window.addEventListener('pageshow', (event) => event.persisted && location.reload())

    const form = document.createElement('form')
    form.method = 'post'
    form.action = '/logout'
    const token = document.createElement('input')
    token.type = 'hidden'
    token.name = '__RequestVerificationToken'
    token.value = csrfToken ?? ''
    form.append(token)
    document.body.append(form)
    form.submit()
}
