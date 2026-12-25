import { computed, reactive, ref, shallowRef } from 'vue'
import type { RateRequest, Rating, RatingReason, Verdict } from '../api/types'

type Change = {
    verdict?: Verdict
    reasons?: RatingReason[]
    words?: string | null
    suggestionId?: string | null | undefined
}

export type Rater = {
    readonly saving: boolean
    /** Why the last tap was not saved. Words show it at their field instead. */
    readonly failed: Error | null
    change: (change: Change) => Promise<void>
    reason: (reason: RatingReason, chosen: boolean) => Promise<void>
    saveWords: (words: string) => Promise<void>
    remove: () => Promise<void>
    /** Sent at once, whatever else is being saved: opening the video on a phone puts this page to sleep. */
    watched: (watched: boolean) => Promise<void>
    /** Sends the tap that failed once more. */
    again: () => Promise<void>
}

/**
 * The owner's rating of one gist. Saving replaces all of it, so each request has what was last saved plus the one change, and waits for
 * the request before it. Words that are typed and not saved are never part of it (research R7).
 */
export function createRater(server: {
    saved: () => Rating | null
    put: (body: RateRequest) => Promise<Rating>
    remove: () => Promise<void>
    show: (rating: Rating | null) => void | Promise<void>
    setWatched: (watched: boolean) => Promise<void>
}): Rater {
    const waiting = ref(0)
    const failure = shallowRef<{ error: Error; send: () => Promise<void> } | null>(null)
    let last: Promise<unknown> = Promise.resolve()

    function inOrder(send: () => Promise<void>): Promise<void> {
        const mine = last.then(send)
        last = mine.catch(() => {})
        return mine
    }

    const send = (change: (saved: Rating | null) => Change) =>
        inOrder(async () => {
            const saved = server.saved()
            const { suggestionId, ...changed } = change(saved)
            const verdict = changed.verdict ?? saved?.verdict
            if (verdict === undefined) throw new Error('This gist has no rating any more. Choose a verdict first.')
            await server.show(
                await server.put({
                    verdict,
                    reasons: changed.reasons ?? saved?.reasons ?? [],
                    words: changed.words !== undefined ? changed.words : (saved?.words ?? null),
                    ...(suggestionId ? { suggestionId } : {}),
                }),
            )
        })

    /** A tap has nowhere to report to, so what went wrong is kept for the buttons. */
    async function tap(work: () => Promise<void>) {
        failure.value = null
        waiting.value++
        try {
            await work()
        } catch (error) {
            failure.value = { error: error as Error, send: work }
        } finally {
            waiting.value--
        }
    }

    return reactive({
        saving: computed(() => waiting.value > 0),
        failed: computed(() => failure.value?.error ?? null),
        change: (change: Change) => tap(() => send(() => change)),
        reason: (reason: RatingReason, chosen: boolean) =>
            tap(() =>
                send((saved) => {
                    const others = (saved?.reasons ?? []).filter((r) => r !== reason)
                    return { reasons: chosen ? [...others, reason] : others }
                }),
            ),
        saveWords: (words: string) => send(() => ({ words: words.trim() === '' ? null : words })),
        remove: () => tap(() => inOrder(async () => (await server.remove(), await server.show(null)))),
        watched: (watched: boolean) => tap(() => server.setWatched(watched)),
        again: async () => {
            if (failure.value) await tap(failure.value.send)
        },
    }) as Rater
}
