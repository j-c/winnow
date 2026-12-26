import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import type { RateRequest, Rating } from '../src/api/client'
import { createRater, type Rater } from '../src/state/rating'

const rating = (more: Partial<Rating> = {}) =>
    ({ verdict: 'skip', reasons: [], words: null, watched: false, ...more }) as unknown as Rating

/** Stands in for the server: it keeps what it is sent, when the test lets it answer. */
let saved = ref<Rating | null>(null)
let asked: { body: RateRequest | null; answer: () => void; refuse: () => void }[]
let rater: Rater

const turn = () => new Promise((resolve) => setTimeout(resolve))
const ask = (body: RateRequest | null, value: Rating | null) =>
    new Promise<Rating | null>((resolve, reject) =>
        asked.push({
            body,
            answer: () => resolve(value),
            refuse: () => reject(new Error('Winnow cannot be reached.')),
        }),
    )

beforeEach(() => {
    saved = ref(null)
    asked = []
    rater = createRater({
        saved: () => saved.value,
        put: (body) => ask(body, rating(body as Partial<Rating>)) as Promise<Rating>,
        show: (now) => void (saved.value = now),
    })
})

describe('the rating that is sent', () => {
    it('is the saved one plus the change', async () => {
        saved.value = rating({ verdict: 'skim', reasons: ['not_my_interest'], words: 'My words' })

        void rater.change({ verdict: 'watch' })
        await turn()

        expect(asked[0]!.body).toEqual({ verdict: 'watch', reasons: ['not_my_interest'], words: 'My words' })
    })

    it('names the suggestion that was on the screen', async () => {
        void rater.change({ verdict: 'watch', suggestionId: 's1' })
        await turn()

        expect(asked[0]!.body).toEqual({ verdict: 'watch', reasons: [], words: null, suggestionId: 's1' })
    })

    it('never says anything about the watched mark, which has its own request', async () => {
        saved.value = rating({ watched: true })
        void rater.change({ verdict: 'skim' })
        await turn()

        expect(asked[0]!.body).not.toHaveProperty('watched')
    })

    it('gets a reason or loses it', async () => {
        saved.value = rating({ reasons: ['not_my_interest'] })
        void rater.reason('gist_was_enough', true)
        await turn()
        asked[0]!.answer()
        await turn()
        void rater.reason('not_my_interest', false)
        await turn()

        expect(asked.map((a) => a.body!.reasons)).toEqual([['not_my_interest', 'gist_was_enough'], ['gist_was_enough']])
    })
})

describe('changes in quick succession', () => {
    it('are sent one after the other, each with what the one before has saved', async () => {
        void rater.change({ verdict: 'watch' })
        void rater.reason('needed_the_detail', true)
        void rater.reason('gist_was_enough', true)
        await turn()
        expect(asked).toHaveLength(1)
        expect(rater.saving).toBe(true)

        for (const n of [0, 1, 2]) {
            asked[n]!.answer()
            await turn()
        }

        expect(asked).toHaveLength(3)
        expect(saved.value).toMatchObject({ verdict: 'watch', reasons: ['needed_the_detail', 'gist_was_enough'] })
        expect(rater.saving).toBe(false)
    })

    it('go on after one that failed, which is not sent again by itself', async () => {
        void rater.change({ verdict: 'watch' })
        void rater.change({ verdict: 'skim' })
        await turn()
        asked[0]!.refuse()
        await turn()
        asked[1]!.answer()
        await turn()

        expect(asked.map((a) => a.body!.verdict)).toEqual(['watch', 'skim'])
        expect(saved.value!.verdict).toBe('skim')
    })
})

describe('a change that failed', () => {
    it('leaves what is saved, says why, and can be tried again', async () => {
        saved.value = rating({ verdict: 'skip' })
        void rater.change({ verdict: 'watch' })
        await turn()
        asked[0]!.refuse()
        await turn()
        expect(saved.value.verdict).toBe('skip')
        expect(rater.failed?.message).toBe('Winnow cannot be reached.')

        void rater.again()
        await turn()
        expect(rater.failed).toBeNull()
        asked[1]!.answer()
        await turn()
        expect(saved.value!.verdict).toBe('watch')
    })
})

describe('that it is saved', () => {
    it('is said only when the server has taken it, and not for good', async () => {
        vi.useFakeTimers()
        try {
            void rater.change({ verdict: 'watch' })
            await vi.advanceTimersByTimeAsync(10_000)
            expect([rater.saving, rater.justSaved]).toEqual([true, false])

            asked[0]!.answer()
            await vi.advanceTimersByTimeAsync(1000)
            expect([rater.saving, rater.justSaved]).toEqual([false, true])
            await vi.advanceTimersByTimeAsync(5000)
            expect(rater.justSaved).toBe(false)
        } finally {
            vi.useRealTimers()
        }
    })

    it('is said after the last of several taps', async () => {
        void rater.change({ verdict: 'watch' })
        void rater.reason('needed_the_detail', true)
        await turn()
        asked[0]!.answer()
        await turn()
        expect(rater.justSaved).toBe(false)
        asked[1]!.answer()
        await turn()

        expect(rater.justSaved).toBe(true)
    })

    it('is not said when one of them failed, but after it was tried again', async () => {
        void rater.change({ verdict: 'watch' })
        void rater.reason('needed_the_detail', true)
        await turn()
        asked[0]!.answer()
        await turn()
        asked[1]!.refuse()
        await turn()
        expect([rater.saving, rater.justSaved]).toEqual([false, false])

        void rater.again()
        await turn()
        asked[2]!.answer()
        await turn()
        expect(rater.justSaved).toBe(true)
    })

    it('is not said about what is no change of the rating', async () => {
        await rater.quietly(() => Promise.resolve())

        expect([rater.failed, rater.justSaved]).toEqual([null, false])
    })
})

it('a reason is not taken for saved when the rating was removed in another window', async () => {
    await rater.reason('gist_was_enough', true)

    expect(rater.failed?.message).toBe('This gist has no rating any more. Choose a verdict first.')
    expect(asked).toEqual([])
})

it('the watched mark does not wait for a rating that is being saved, and says when it failed', async () => {
    let tries = 0
    const mark = async () => {
        if (++tries === 1) throw new Error('Winnow cannot be reached.')
    }
    void rater.change({ verdict: 'watch' })
    await rater.quietly(mark)
    expect(asked).toHaveLength(1)
    expect(rater.failed?.message).toBe('Winnow cannot be reached.')

    await rater.again()
    expect([tries, rater.failed]).toEqual([2, null])
})

it('removing waits its turn too', async () => {
    saved.value = rating()
    void rater.change({ verdict: 'watch' })
    void rater.save(() => ask(null, null).then(() => void (saved.value = null)))
    await turn()
    asked[0]!.answer()
    await turn()
    expect(asked[1]!.body).toBeNull()
    asked[1]!.answer()
    await turn()

    expect(saved.value).toBeNull()
})
