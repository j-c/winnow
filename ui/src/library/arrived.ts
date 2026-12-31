import { ref, shallowRef, watch } from 'vue'
import type { LocationQuery, Router } from 'vue-router'
import { announce } from '../layout/announce'
import { search } from './search'

/*
 * What came of a video that was sent to Winnow from elsewhere, such as the share menu of a phone (008, contracts/adding.md, "In the
 * library"). Winnow's address /add has done what there was to do and says so in the address of the library. The page only shows it: it
 * never adds anything because of an address, whoever made that.
 */

export interface Message {
    words: string
    kind: 'done' | 'question' | 'problem'
}
export interface Arrival {
    /** For the field. */
    text: string
    message: Message
}

const WORDS = ['ask', 'novideo', 'added'] as const
const MOST = 500

/** What stands in the field for a link. It is in the library or in the bar, and what is typed in one is in the other after a change of the layout. */
export const link = ref('')

/** What is said at that field. It is about what stands there, so it goes when that is changed. */
export const message = shallowRef<Message | null>(null)
watch(link, () => (message.value = null), { flush: 'sync' })

function valueOf(query: LocationQuery, word: (typeof WORDS)[number]): string | null {
    const value = query[word]
    if (value === undefined) return null
    return ((Array.isArray(value) ? value[0] : value) ?? '').trim().slice(0, MOST)
}

export function arrivalIn(query: LocationQuery): Arrival | null {
    const ask = valueOf(query, 'ask')
    if (ask) {
        const words = 'Winnow does not know who sent this link. Press “Get gist” to add it.'
        return { text: ask, message: { words, kind: 'question' } }
    }
    const text = valueOf(query, 'novideo')
    if (text !== null) {
        const words = text ? 'There is no YouTube video in this.' : 'Nothing arrived. Share the video again.'
        return { text, message: { words, kind: 'problem' } }
    }
    if (valueOf(query, 'added')) return { text: '', message: { words: 'Added. Its gist is being made.', kind: 'done' } }
    return null
}

/** Shows it once. The address is that of the library again afterwards, so that nothing is said a second time when it is loaded again. */
export async function takeArrival(router: Router): Promise<void> {
    const { path, query, hash } = router.currentRoute.value
    const arrival = arrivalIn(query)
    if (arrival === null) return
    link.value = arrival.text
    message.value = arrival.message
    if (arrival.message.kind !== 'problem') announce(arrival.message.words) // a problem is an alert where it stands
    if (arrival.message.kind === 'done') {
        search.end()
        // After the click, and not when the finger comes down: the list moves up when the message goes.
        document.addEventListener('click', () => (message.value = null), { once: true })
    }
    const rest = Object.fromEntries(Object.entries(query).filter(([name]) => !WORDS.some((word) => word === name)))
    await router.replace({ path, query: rest, hash })
}
