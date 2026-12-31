import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { effectScope, watch } from 'vue'
import { KEPT, MOST, PAUSE, TabSearch } from '../src/library/search'

let search: TabSearch
beforeEach(() => {
    vi.useFakeTimers()
    search = new TabSearch(null)
})
afterEach(() => vi.useRealTimers())

describe('words', () => {
    it.each(['sourdough', 'é', '7', 'c#', '日本', '  a '])('%j is something to search for', (typed) => {
        search.words = typed

        expect(search.isSet).toBe(true)
    })

    it.each(['', '   ', '...', '#', '–', '🍞'])('%j is not, so the whole library stays', (typed) => {
        search.words = typed
        vi.advanceTimersByTime(PAUSE)

        expect(search.isSet).toBe(false)
        expect(search.asked).toBeNull()
        expect(search.words).toBe(typed)
    })

    it('are asked for when no letter came for a moment, and only once', () => {
        const asked: unknown[] = []
        const scope = effectScope()
        scope.run(() =>
            watch(
                () => search.asked,
                (now) => asked.push(now),
                { flush: 'sync' },
            ),
        )

        for (const typed of ['s', 'so', 'sou']) {
            search.words = typed
            vi.advanceTimersByTime(PAUSE - 1)
        }
        expect(asked).toEqual([])
        vi.advanceTimersByTime(1)
        expect(asked).toEqual([{ words: 'sou', verdicts: [], tags: [], untagged: false }])

        search.words = 'sou ' // a space changes nothing in what fits
        vi.advanceTimersByTime(PAUSE)
        expect(asked).toHaveLength(1)
        scope.stop()
    })

    it('are cut where the server stops reading, and never in the middle of a character', () => {
        search.words = 'a'.repeat(MOST + 5)
        expect(search.words).toHaveLength(MOST)

        search.words = 'a'.repeat(MOST - 1) + '🍞'
        expect(search.words).toBe('a'.repeat(MOST - 1))
    })

    it('that are gone bring the library back at once', () => {
        search.words = 'rye'
        vi.advanceTimersByTime(PAUSE)

        search.words = ''
        expect(search.asked).toBeNull()
    })
})

describe('verdicts', () => {
    it('are asked for at once, in the order of their buttons, and a second press takes one away', () => {
        search.toggle('skip')
        expect(search.asked).toMatchObject({ words: '', verdicts: ['skip'] })
        search.toggle('watch')
        expect(search.asked).toMatchObject({ words: '', verdicts: ['watch', 'skip'] })

        search.toggle('skip')
        search.toggle('watch')
        expect(search.asked).toBeNull()
        expect(search.isSet).toBe(false)
    })

    it('take along what was just typed, and marks count for nothing beside them', () => {
        search.words = 'rye'
        search.toggle('skim')
        expect(search.asked).toMatchObject({ words: 'rye', verdicts: ['skim'] })

        search.words = '...'
        vi.advanceTimersByTime(PAUSE)
        expect(search.asked).toMatchObject({ words: '', verdicts: ['skim'] })
    })
})

describe('tags', () => {
    it('are asked for at once, in the order in which they were chosen, and a second press takes one away', () => {
        search.toggleTag('sourdough')
        search.toggleTag('baking')
        expect(search.asked).toEqual({ words: '', verdicts: [], tags: ['sourdough', 'baking'], untagged: false })

        search.toggleTag('sourdough')
        expect(search.tags).toEqual(['baking'])
        search.toggleTag('baking')
        expect(search.asked).toBeNull()
    })

    it('and the lack of any are never asked for together', () => {
        search.toggleTag('baking')
        search.toggleUntagged()
        expect(search.asked).toMatchObject({ tags: [], untagged: true })

        search.toggleTag('baking')
        expect(search.asked).toMatchObject({ tags: ['baking'], untagged: false })
        search.toggleUntagged()
        search.toggleUntagged()
        expect(search.asked).toBeNull()
    })
})

describe('clearing', () => {
    it('empties it at once, and what was just typed is not asked for any more', () => {
        search.toggle('watch')
        search.toggleTag('baking')
        search.words = 'rye'
        vi.advanceTimersByTime(PAUSE)
        search.words = 'rye bread'

        search.clear()
        expect([search.words, search.verdicts, search.tags, search.isSet]).toEqual(['', [], [], false])
        expect(search.asked).toBeNull()
        vi.advanceTimersByTime(PAUSE)
        expect(search.asked).toBeNull()
    })
})

describe('keeping it in the tab', () => {
    let tab: Map<string, string>
    /** The storage of a tab, and the search after its page was loaded again. */
    const load = () =>
        new TabSearch({
            getItem: (name) => tab.get(name) ?? null,
            setItem: (name, value) => void tab.set(name, value),
            removeItem: (name) => void tab.delete(name),
        })
    beforeEach(() => (tab = new Map()))

    it('writes nothing while nothing is set', () => {
        const search = load()
        search.words = '...'
        vi.advanceTimersByTime(PAUSE)
        search.isFiltering = true

        expect(tab.size).toBe(0)
        expect([search.isSet, search.asked]).toEqual([false, null])
    })

    it('has everything again after loading, asks at once, and is open on a phone', () => {
        const before = load()
        before.words = ' Crème '
        before.toggle('skip')
        before.toggle('watch')
        before.toggleTag('sourdough')
        before.toggleTag('baking')

        const after = load()
        expect(after.asked).toEqual({
            words: 'Crème',
            verdicts: ['watch', 'skip'],
            tags: ['sourdough', 'baking'],
            untagged: false,
        })
        expect([after.words, after.isFiltering]).toEqual(['Crème', false])

        after.toggleUntagged()
        expect(load().asked).toMatchObject({ tags: [], untagged: true })
    })

    it('knows whether the similar ones were wanted, until the search changes', () => {
        const before = load()
        before.wantSimilar()
        expect(before.wantsSimilar).toBe(false) // there is nothing that they could be similar to
        before.toggle('watch')
        before.wantSimilar()

        const after = load()
        expect(after.wantsSimilar).toBe(true)
        after.toggle('skim')
        expect(after.wantsSimilar).toBe(false)
        expect(load().wantsSimilar).toBe(false)
    })

    it.each([(search: TabSearch) => search.clear(), (search: TabSearch) => search.end()])(
        'forgets it when it ends',
        (stop) => {
            const search = load()
            search.toggle('watch')
            expect(tab.size).toBe(1)
            stop(search)

            expect(tab.size).toBe(0)
            expect(load().asked).toBeNull()
        },
    )

    it.each([
        'no JSON',
        'null',
        '5',
        '{}',
        '{"words":"rye"}',
        '{"words":5,"verdicts":[],"tags":[],"untagged":false,"similar":false}',
        '{"words":"rye","verdicts":["read"],"tags":[],"untagged":false,"similar":false}',
        '{"words":"rye","verdicts":"watch","tags":[],"untagged":false,"similar":false}',
        '{"words":"rye","verdicts":[],"tags":[5],"untagged":false,"similar":false}',
        '{"words":"rye","verdicts":[],"tags":{},"untagged":false,"similar":false}',
        '{"words":"rye","verdicts":[],"tags":[],"untagged":"yes","similar":false}',
        '{"words":"rye","verdicts":[],"tags":[],"untagged":false}',
        '{"words":" - ","verdicts":[],"tags":[],"untagged":false,"similar":false}',
    ])('starts without a search when it finds %s', (kept) => {
        tab.set(KEPT, kept)

        expect(load().asked).toBeNull()
    })
})

describe('when a video was added', () => {
    it('it is off, and the filters are closed', () => {
        expect(search.isFiltering).toBe(false)
        search.words = 'rye'
        search.isFiltering = true
        search.toggleTag('baking')
        search.clear()
        expect(search.isFiltering).toBe(true) // for the next one
        search.toggleTag('baking')
        search.end()

        expect([search.words, search.tags, search.asked]).toEqual(['', [], null])
        expect(search.isFiltering).toBe(false)
    })
})
