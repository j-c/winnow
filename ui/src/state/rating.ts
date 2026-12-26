import { computed, reactive, ref, shallowRef } from 'vue'
import type { RateRequest, Rating, RatingReason, Verdict } from '../api/types'

type Change = {
    verdict?: Verdict
    reasons?: RatingReason[]
    suggestionId?: string | null | undefined
}

export type Rater = {
    readonly saving: boolean
    /** For some seconds after the server has taken every tap. */
    readonly justSaved: boolean
    /** Why the last tap was not saved. */
    readonly failed: Error | null
    change: (change: Change) => Promise<void>
    reason: (reason: RatingReason, chosen: boolean) => Promise<void>
    /** Another change of this rating, which waits its turn too. */
    save: (work: () => Promise<void>) => Promise<void>
    /** Something that is no change of the rating. It does not wait, and only a failure is told. */
    quietly: (work: () => Promise<void>) => Promise<void>
    /** Sends the tap that failed once more. */
    again: () => Promise<void>
}

const savedIsSaidFor = 4000

/**
 * The owner's rating of one gist. Saving replaces all of it, so each request has what was last saved plus the one change, and waits for
 * the request before it (research R7). What the buttons do not show, such as words in an older rating, stays that way.
 */
export function createRater(server: {
    saved: () => Rating | null
    put: (body: RateRequest) => Promise<Rating>
    show: (rating: Rating) => void | Promise<void>
}): Rater {
    const waiting = ref(0)
    const failure = shallowRef<{ error: Error; again: () => Promise<void> } | null>(null)
    const justSaved = ref(false)
    let fading: ReturnType<typeof setTimeout> | undefined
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
                    words: saved?.words ?? null,
                    ...(suggestionId ? { suggestionId } : {}),
                }),
            )
        })

    /** Nobody waits for a tap, so what became of it is kept for the page. */
    async function attempt(work: () => Promise<void>, isRating = true): Promise<void> {
        failure.value = null
        if (isRating) {
            justSaved.value = false
            waiting.value++
        }
        try {
            await work()
        } catch (error) {
            failure.value = { error: error as Error, again: () => attempt(work, isRating) }
        }
        if (!isRating || --waiting.value > 0 || failure.value) return
        justSaved.value = true
        clearTimeout(fading)
        fading = setTimeout(() => (justSaved.value = false), savedIsSaidFor)
    }

    return reactive({
        saving: computed(() => waiting.value > 0),
        justSaved,
        failed: computed(() => failure.value?.error ?? null),
        change: (change: Change) => attempt(() => send(() => change)),
        reason: (reason: RatingReason, chosen: boolean) =>
            attempt(() =>
                send((saved) => {
                    const others = (saved?.reasons ?? []).filter((r) => r !== reason)
                    return { reasons: chosen ? [...others, reason] : others }
                }),
            ),
        save: (work: () => Promise<void>) => attempt(() => inOrder(work)),
        quietly: (work: () => Promise<void>) => attempt(work, false),
        again: async () => {
            await failure.value?.again()
        },
    }) as Rater
}
