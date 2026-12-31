import { InfiniteQueryObserver, QueryClient, QueryObserver } from '@tanstack/vue-query'
import { afterEach, beforeEach, describe, expect, it, onTestFinished, vi } from 'vitest'
import type { CheckStatus, FoundPage, ItemDetail, ItemPage, ItemSummary, RunningCheck } from '../src/api/types'
import { foundKey, Library, withItem, withoutItem } from '../src/api/library'
import type { Match, Search } from '../src/library/search'

const item = (id: string, more: Partial<ItemSummary> = {}) =>
    ({ id, status: 'done', verdict: 'watch', ownersVerdict: null, ...more }) as ItemSummary
const page = (...ids: string[]): ItemPage => ({ items: ids.map((id) => item(id)), nextCursor: null })
const ids = (pages: ItemPage[]) => pages.map((p) => p.items.map((i) => i.id).join(' '))

describe('a change of an item', () => {
    it('replaces its row where it stands', () => {
        const pages = withItem([page('9', '8'), page('7', '6')], item('7', { ownersVerdict: 'skip' }))

        expect(ids(pages)).toEqual(['9 8', '7 6'])
        expect(pages[1]!.items[0]!.ownersVerdict).toBe('skip')
    })

    it('puts a new one on top, also of an empty library', () => {
        expect(ids(withItem([page('8'), page('7')], item('9')))).toEqual(['9 8', '7'])
        expect(ids(withItem([page()], item('9')))).toEqual(['9'])
    })

    it('ignores an older one whose page was not loaded', () => {
        const pages = [page('9', '8')]

        expect(withItem(pages, item('3'))).toBe(pages)
    })

    it('takes a deleted one out', () => {
        expect(ids(withoutItem([page('9', '8'), page('7')], '8'))).toEqual(['9', '7'])
    })
})

/** Questions to the server that are answered when the test says so, in any order. */
function server<T>() {
    const asked: { cursor: string | null; answer: (value: T) => void; refuse: () => void }[] = []
    const ask = (cursor: string | null = null) =>
        new Promise<T>((answer, refuse) => asked.push({ cursor, answer, refuse: () => refuse(new Error('no')) }))
    const question = (n: number) => vi.waitFor(() => (expect(asked.length).toBeGreaterThan(n), asked[n]!))
    return { asked, ask, question }
}

const nobodyAsks = () => Promise.reject(new Error('There is no search.'))

describe('the library', () => {
    let client: QueryClient
    let library: Library
    const list = () => client.getQueryData<{ pages: ItemPage[] }>(['items'])!.pages
    const rows = () => list().flatMap((p) => p.items)
    const gist = (id: string) => client.getQueryData<ItemDetail>(['item', id])

    beforeEach(() => {
        client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
        library = new Library(client, nobodyAsks)
        client.setQueryData(['items'], { pages: [page('9', '8')], pageParams: [null] })
        client.setQueryData(['item', '8'], { ...item('8'), gist: { tldr: 'Eight' } })
    })

    it('shows a change in the list and in the gist at once', async () => {
        library.changed(item('8', { ownersVerdict: 'skip', watched: true }))

        expect(rows()[1]).toMatchObject({ id: '8', ownersVerdict: 'skip', watched: true })
        expect(gist('8')).toMatchObject({ ownersVerdict: 'skip', watched: true, gist: { tldr: 'Eight' } })
        await vi.waitFor(() => expect(client.getQueryState(['item', '8'])!.isInvalidated).toBe(true)) // the rest is read again
    })

    it('forgets a deleted item, and says that it is gone', () => {
        library.deleted('8')

        expect(rows().map((i) => i.id)).toEqual(['9'])
        expect(gist('8')).toBeUndefined()
        expect(library.isGone('8')).toBe(true)
        expect(library.isGone('9')).toBe(false)
    })

    describe('while the list is read', () => {
        const { asked, ask, question } = server<ItemPage>()
        let observer: InfiniteQueryObserver<ItemPage, Error, { pages: ItemPage[] }, string[], string | null>
        let stop: () => void

        beforeEach(() => {
            asked.length = 0
            client.setQueryData(['items'], {
                pages: [
                    { ...page('9', '8'), nextCursor: '8' },
                    { ...page('7', '6'), nextCursor: '6' },
                ],
                pageParams: [null, '8'],
            })
            observer = new InfiniteQueryObserver(client, {
                queryKey: ['items'],
                queryFn: ({ pageParam }) => ask(pageParam),
                initialPageParam: null as string | null,
                getNextPageParam: (p) => p.nextCursor,
                staleTime: Infinity,
            })
            stop = observer.subscribe(() => {})
        })
        afterEach(() => stop())

        it('no change is lost, whichever page was read when it came', async () => {
            const reading = observer.refetch()
            const first = await question(0)
            library.changed(item('8', { status: 'failed' }))
            first.answer({ ...page('9', '8'), nextCursor: '8' })
            const second = await question(1)
            library.changed(item('9', { ownersVerdict: 'skim' })) // its page has been read already
            library.changed(item('a')) // newer than all
            library.deleted('6')
            second.answer({ ...page('7', '6'), nextCursor: '6' })
            await reading

            expect(ids(list())).toEqual(['a 9 8', '7'])
            expect(rows().map((i) => i.status)).toEqual(['done', 'done', 'failed', 'done'])
            expect(rows()[1]!.ownersVerdict).toBe('skim')
        })

        it('older rows are added below without undoing a change above', async () => {
            const reading = observer.fetchNextPage()
            const next = await question(0)
            expect(next.cursor).toBe('6')
            library.changed(item('9', { ownersVerdict: 'skip' }))
            library.changed(item('a'))
            next.answer(page('5'))
            await reading

            expect(ids(list())).toEqual(['a 9 8', '7 6', '5'])
            expect(rows()[1]!.ownersVerdict).toBe('skip')
        })

        it('what came before the connection was lost does not undo what is read after it', async () => {
            void observer.refetch()
            await question(0)
            library.changed(item('8', { status: 'queued' })) // and finished while there was no connection
            library.readAgain()
            const again = await question(1)
            again.answer(page('9', '8'))

            await vi.waitFor(() => expect(ids(list())).toEqual(['9 8']))
            expect(rows()[1]!.status).toBe('done')
        })
    })

    it('shows the newer of two answers about a gist, also when the older one comes last', async () => {
        const { ask, question } = server<ItemDetail>()
        const observer = new QueryObserver(client, { queryKey: ['item', '8'], queryFn: () => ask() })
        const stop = observer.subscribe(() => {})
        const first = await question(0)
        library.changed(item('8'))
        const second = await question(1)
        second.answer({ ...item('8'), gist: { tldr: 'New' } } as ItemDetail)
        first.answer({ ...item('8'), gist: { tldr: 'Old' } } as ItemDetail)

        await vi.waitFor(() => expect(gist('8')!.gist!.tldr).toBe('New'))
        await new Promise((resolve) => setTimeout(resolve))
        expect(gist('8')!.gist!.tldr).toBe('New')
        stop()
    })

    it.each([
        ['a change comes in', () => library.changed(item('8'))],
        ['the connection is back', () => library.readAgain()],
    ])('starts the first read of a gist anew when %s before it is answered', async (_, happens) => {
        const { ask, question } = server<ItemDetail>()
        const observer = new QueryObserver(client, { queryKey: ['item', '8'], queryFn: () => ask() })
        const stop = observer.subscribe(() => {})
        await question(0) // it may never be answered
        happens()
        const second = await question(1)
        second.answer({ ...item('8'), gist: { tldr: 'New' } } as ItemDetail)

        await vi.waitFor(() => expect(gist('8')!.gist!.tldr).toBe('New'))
        stop()
    })

    it('ignores the answer to an own change when something newer came meanwhile', async () => {
        const { ask, question } = server<ItemSummary>()
        const retrying = library.change(() => ask())
        library.changed(item('9')) // another one does not matter
        library.changed(item('8', { status: 'fetching_captions' }))
        ;(await question(0)).answer(item('8', { status: 'queued' }))
        await retrying

        expect(rows()[1]!.status).toBe('fetching_captions')
    })

    it('shows the answer to an own change when nothing newer came', async () => {
        await library.change(() => Promise.resolve(item('8', { status: 'queued' })))

        expect(rows()[1]!.status).toBe('queued')
        expect(gist('8')!.status).toBe('queued')
    })
})

describe('the tags, which only the server can count', () => {
    let library: Library
    let asked: number
    const settled = () => new Promise((done) => setTimeout(done))

    beforeEach(async () => {
        const client = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: Infinity } } })
        library = new Library(client, nobodyAsks)
        client.setQueryData(['items'], { pages: [page('9', '8')], pageParams: [null] })
        asked = 0
        const observer = new QueryObserver(client, { queryKey: ['tags', 'any'], queryFn: () => ++asked })
        onTestFinished(observer.subscribe(() => {}))
        await vi.waitFor(() => expect(asked).toBe(1))
    })

    it('are asked for again when a gist was finished, deleted or given another verdict', async () => {
        library.changed(item('8'))
        await vi.waitFor(() => expect(asked).toBe(2))
        library.deleted('9')
        await vi.waitFor(() => expect(asked).toBe(3))
        await library.edit('8', { ownersVerdict: null }, () => null)
        await vi.waitFor(() => expect(asked).toBe(4))
        library.changed(item('7', { status: 'summarising' }))
        await settled()

        expect(asked).toBe(4)
    })
})

describe('the found lists beside the library', () => {
    let client: QueryClient
    let library: Library
    const found = (exact: number, ...ids: string[]): FoundPage => ({
        ...page(...ids),
        found: { exact, similar: 0 },
        matches: {},
    })
    const search = (words: string, ...tags: string[]): Search => ({ words, verdicts: [], tags, untagged: false })
    const key = (words: string, ...tags: string[]) => foundKey(search(words, ...tags), 'exact')
    const pagesOf = (...of: [string, ...string[]]) => client.getQueryData<{ pages: FoundPage[] }>(key(...of))!.pages
    /** What was asked for one item in one search, and is answered when the test says so. */
    let asked: {
        search: Search
        match: Match
        id: string
        answer: (page: FoundPage) => void
        refuse: (why: Error) => void
    }[]
    const all = () => new Promise((resolve) => setTimeout(resolve)) // the answers have been taken
    const inLibraryNow = () => client.getQueryData<{ pages: ItemPage[] }>(['items'])!.pages

    beforeEach(() => {
        client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
        asked = []
        library = new Library(
            client,
            (search, match, id) => new Promise((answer, refuse) => asked.push({ search, match, id, answer, refuse })),
        )
        client.setQueryData(['items'], { pages: [page('9', '8')], pageParams: [null] })
        client.setQueryData(key('rye'), { pages: [found(3, '8', '5'), found(3, '2')], pageParams: [null, '5'] })
        client.setQueryData(key('oven'), { pages: [found(1, '8')], pageParams: [null] })
    })

    it('show a change where the item stands, in each of them', () => {
        library.changed(item('8', { ownersVerdict: 'skip' }))

        expect(inLibraryNow()[0]!.items[1]!.ownersVerdict).toBe('skip')
        expect(pagesOf('rye')[0]!.items[0]!.ownersVerdict).toBe('skip')
        expect(pagesOf('oven')[0]!.items[0]!.ownersVerdict).toBe('skip')
        expect(pagesOf('rye')[0]!.found.exact).toBe(3)
    })

    it('show an own change too', async () => {
        await library.edit('2', { ownersVerdict: 'skim' }, () => null)

        expect(pagesOf('rye')[1]!.items[0]!.ownersVerdict).toBe('skim')
    })

    it('ask the server about what they do not have, and take it in at its place, counted once', async () => {
        library.changed(item('6'))

        expect(ids(pagesOf('rye'))).toEqual(['8 5', '2'])
        expect(asked.map(({ search, id }) => [search.words, id])).toEqual([['rye', '6'], ['oven', '6']]) // prettier-ignore
        const why = { in: 'quote' as const, text: 'rye', marks: [{ start: 0, length: 3 }] }
        asked[0]!.answer({ ...found(1, '6'), matches: { 6: why } })
        asked[1]!.answer(found(0)) // it does not fit there
        await all()
        expect(pagesOf('rye')[0]!.matches).toEqual({ 6: why })

        expect(ids(pagesOf('rye'))).toEqual(['8 6 5', '2'])
        expect(pagesOf('rye')[0]!.found.exact).toBe(4)
        expect(ids(pagesOf('oven'))).toEqual(['8'])
        expect(pagesOf('oven')[0]!.found.exact).toBe(1)

        library.changed(item('6', { status: 'failed' }))
        expect(asked.filter(({ search }) => search.words === 'rye')).toHaveLength(1) // it is there now
        expect(pagesOf('rye')[0]!.items[1]!.status).toBe('failed')
        expect(pagesOf('rye')[0]!.found.exact).toBe(4)
    })

    it('take in the newest and the oldest at the ends, and leave what is on a page that was not read', async () => {
        library.changed(item('a'))
        library.changed(item('1'))
        for (const { search, id, answer } of asked) answer(search.words === 'rye' ? found(1, id) : found(0))
        await all()
        expect(ids(pagesOf('rye'))).toEqual(['a 8 5', '2 1'])
        expect(pagesOf('rye')[0]!.found.exact).toBe(5)

        client.setQueryData(key('oven'), { pages: [{ ...found(7, '8'), nextCursor: '8' }], pageParams: [null] })
        asked.length = 0
        library.changed(item('3'))
        expect(asked.map(({ search }) => search.words)).toEqual(['rye'])
        expect(pagesOf('oven')[0]!.found.exact).toBe(7)
    })

    it('ask again when it changed meanwhile, and drop the first answer', async () => {
        library.changed(item('6', { status: 'summarising' }))
        library.changed(item('6'))
        const [first, , second] = asked
        second!.answer(found(1, '6'))
        first!.answer({ ...found(1), items: [item('6', { status: 'summarising' })] })
        await all()
        expect(pagesOf('rye')[0]!.items.find((i) => i.id === '6')!.status).toBe('done')
        expect(pagesOf('rye')[0]!.found.exact).toBe(4)

        library.changed(item('4'))
        library.deleted('4')
        asked.at(-2)!.answer(found(1, '4'))
        await all()
        expect(ids(pagesOf('rye'))).toEqual(['8 6 5', '2'])
    })

    it('stay as they are without an answer, or when the search was given up meanwhile', async () => {
        library.changed(item('6'))
        asked[0]!.refuse(new Error('no'))
        client.removeQueries({ queryKey: key('oven') })
        asked[1]!.answer(found(1, '6'))
        await all()

        expect(ids(pagesOf('rye'))).toEqual(['8 5', '2'])
        expect(client.getQueryData(key('oven'))).toBeUndefined()
    })

    it('do not lose what came in while more of the list was read', async () => {
        const { ask, question } = server<FoundPage>()
        const observer = new InfiniteQueryObserver(client, {
            queryKey: key('rye'),
            queryFn: ({ pageParam }) => ask(pageParam as string | null),
            initialPageParam: null as string | null,
            getNextPageParam: () => '2',
            staleTime: Infinity,
        })
        const stop = observer.subscribe(() => {})
        library.changed(item('6'))
        const more = observer.fetchNextPage()
        const next = await question(0)
        asked[0]!.answer(found(1, '6'))
        await all()
        expect(ids(pagesOf('rye'))).toEqual(['8 6 5', '2'])

        next.answer(found(3, '1'))
        await more
        asked.at(-1)!.answer(found(1, '6'))
        await all()
        expect(ids(pagesOf('rye'))).toEqual(['8 6 5', '2', '1'])
        expect(pagesOf('rye')[0]!.found.exact).toBe(4)
        stop()
    })

    it('of similar ones have a number of their own', async () => {
        const similarKey = foundKey(search('rye'), 'similar')
        const similar = () => client.getQueryData<{ pages: FoundPage[] }>(similarKey)!.pages
        const both = (exact: number, similar: number, ...ids: string[]) => ({
            ...page(...ids),
            found: { exact, similar },
            matches: {},
        })
        client.setQueryData(similarKey, { pages: [both(3, 2, '7', '3')], pageParams: [null] })

        library.changed(item('6'))
        const [forExact, forSimilar] = ['exact', 'similar'].map((match) =>
            asked.find((a) => a.search.words === 'rye' && a.match === match)!,
        )
        forExact!.answer(both(0, 1))
        forSimilar!.answer(both(0, 1, '6'))
        await all()
        expect(ids(similar())).toEqual(['7 6 3'])
        expect(similar()[0]!.found).toEqual({ exact: 3, similar: 3 })
        expect(ids(pagesOf('rye'))).toEqual(['8 5', '2'])

        library.deleted('7')
        expect(ids(similar())).toEqual(['6 3'])
        expect(similar()[0]!.found).toEqual({ exact: 3, similar: 2 })
        expect(pagesOf('rye')[0]!.found.exact).toBe(3)
    })

    it('never have one twice: what stands among the similar ones stays there when it fits exactly now', async () => {
        const similarKey = foundKey(search('rye'), 'similar')
        client.setQueryData(similarKey, { pages: [found(3, '7')], pageParams: [null] })

        library.changed(item('7', { ownersVerdict: 'skip' }))

        expect(asked.map(({ search }) => search.words)).toEqual(['oven'])
        expect(client.getQueryData<{ pages: FoundPage[] }>(similarKey)!.pages[0]!.items[0]!.ownersVerdict).toBe('skip')
    })

    it('are told apart, also when one search has only more tags than the other', async () => {
        client.setQueryData(key('', 'bread'), { pages: [found(2, '8', '5')], pageParams: [null] })
        client.setQueryData(key('', 'bread', 'rye'), { pages: [found(1, '5')], pageParams: [null] })

        library.changed(item('6'))
        asked.find(({ search }) => search.tags.length === 1)!.answer(found(1, '6'))
        await all()

        expect(ids(pagesOf('', 'bread'))).toEqual(['8 6 5'])
        expect(ids(pagesOf('', 'bread', 'rye'))).toEqual(['5'])
    })

    it('lose a deleted one, and count one less only where it was', () => {
        library.deleted('2')

        expect(ids(pagesOf('rye'))).toEqual(['8 5', ''])
        expect(pagesOf('rye')[0]!.found.exact).toBe(2)
        expect(pagesOf('oven')[0]!.found.exact).toBe(1)
    })

    it('are not undone by answers on their way, whichever list was asked for', async () => {
        const forLibrary = server<ItemPage>()
        const forFound = server<FoundPage>()
        const start = <P>(queryKey: readonly unknown[], ask: (cursor: string | null) => Promise<P>) => {
            const observer = new InfiniteQueryObserver(client, {
                queryKey,
                queryFn: () => ask(null),
                initialPageParam: null,
                getNextPageParam: () => null,
                staleTime: Infinity,
            })
            const stop = observer.subscribe(() => {})
            return { reading: observer.refetch(), stop }
        }
        const lists = [start(['items'], forLibrary.ask), start(key('oven'), forFound.ask)]
        const [first, second] = [await forLibrary.question(0), await forFound.question(0)]

        library.changed(item('8', { ownersVerdict: 'skip' }))
        library.deleted('7')
        second.answer(found(2, '8', '7'))
        await lists[1]!.reading
        library.changed(item('9', { ownersVerdict: 'skim' })) // the other one is still being read
        first.answer(page('9', '8', '7'))
        await lists[0]!.reading

        expect(ids(inLibraryNow())).toEqual(['9 8'])
        expect(inLibraryNow()[0]!.items.map((i) => i.ownersVerdict)).toEqual(['skim', 'skip'])
        expect(ids(pagesOf('oven'))).toEqual(['8'])
        expect(pagesOf('oven')[0]!.items[0]!.ownersVerdict).toBe('skip')
        expect(pagesOf('oven')[0]!.found.exact).toBe(1)
        lists.forEach(({ stop }) => stop())
    })

    it('go on as before when a search was given up without an answer', async () => {
        const { ask, question } = server<FoundPage>()
        const observer = new InfiniteQueryObserver(client, {
            queryKey: key('tides'),
            queryFn: ({ signal }) => (signal.aborted ? Promise.reject(new Error('late')) : ask()),
            initialPageParam: null,
            getNextPageParam: () => null,
            gcTime: 0,
        })
        const stop = observer.subscribe(() => {})
        await question(0)
        stop()
        await vi.waitFor(() => expect(client.getQueryCache().find({ queryKey: key('tides') })).toBeUndefined())

        library.changed(item('8', { ownersVerdict: 'skip' }))
        expect(pagesOf('oven')[0]!.items[0]!.ownersVerdict).toBe('skip')
    })

    it('know the row of a gist that is opened, also when the library has not come that far', () => {
        expect(library.rowOf('9')!.id).toBe('9')
        expect(library.rowOf('2')!.id).toBe('2')
        expect(library.rowOf('1')).toBeUndefined()
        expect(library.rowOf(undefined)).toBeUndefined()
    })
})

describe('what becomes of a video', () => {
    let client: QueryClient
    let library: Library
    let over: string[]
    beforeEach(() => {
        client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
        library = new Library(client, nobodyAsks)
        over = []
        library.onOver = ({ id, status }) => over.push(`${id} ${status}`)
    })

    it('is told once, whether a list shows it or not', () => {
        library.changed(item('9', { status: 'summarising' }))
        library.changed(item('8', { status: 'queued' }))
        expect(over).toEqual([])

        library.changed(item('9'))
        library.changed(item('9', { watched: true }))
        library.changed(item('8', { status: 'failed' }))
        expect(over).toEqual(['9 done', '8 failed'])
    })

    it('is not told of one that was over before', () => {
        library.changed(item('9'))
        library.changed(item('9', { ownersVerdict: 'skip' }))
        library.changed(item('8', { status: 'queued' }))
        library.deleted('8')
        library.changed(item('8'))

        expect(over).toEqual([])
    })

    it('is told when a list that is read again shows it', async () => {
        const { ask, question } = server<ItemPage>()
        const observer = new InfiniteQueryObserver(client, {
            queryKey: ['items'],
            queryFn: () => ask(),
            initialPageParam: null,
            getNextPageParam: () => null,
            staleTime: Infinity,
        })
        const stop = observer.subscribe(() => {})
        ;(await question(0)).answer({ ...page('8'), items: [item('9', { status: 'fetching_captions' }), item('8')] })
        await vi.waitFor(() => expect(client.isFetching()).toBe(0))
        expect(over).toEqual([])

        library.readAgain() // after the connection was lost
        ;(await question(1)).answer(page('9', '8'))
        await vi.waitFor(() => expect(over).toEqual(['9 done']))
        stop()
    })
})

describe('the check of the taste', () => {
    const key = ['taste', 'check']
    const check = (running: RunningCheck | null) => ({ running }) as CheckStatus
    const at = (done: number): RunningCheck => ({ startedAt: '2026-01-01T00:00:00Z', done, total: 4 })
    let client: QueryClient
    let library: Library
    let stop: () => void
    let asked: ReturnType<typeof server<CheckStatus>>
    const running = () => client.getQueryData<CheckStatus>(key)?.running
    const allIsAnswered = () => vi.waitFor(() => expect(client.isFetching()).toBe(0))

    beforeEach(async () => {
        client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
        library = new Library(client, nobodyAsks)
        asked = server<CheckStatus>()
        stop = new QueryObserver(client, { queryKey: key, queryFn: () => asked.ask() }).subscribe(() => {})
        await asked.question(0)
    })
    afterEach(() => stop())

    it('shows how far it is without reading, and reads its result at the end', async () => {
        asked.asked[0]!.answer(check(null))
        await allIsAnswered()

        await library.checked(at(1))
        expect(running()).toEqual(at(1))
        expect(asked.asked).toHaveLength(1)

        void library.checked(null)
        ;(await asked.question(1)).answer(check(null))
        await allIsAnswered()
        expect(running()).toBeNull()
    })

    it('an answer that was on its way when it started does not undo that', async () => {
        asked.asked[0]!.answer(check(null))
        await allIsAnswered()
        library.readAgain() // after the connection was made
        const older = await asked.question(1)

        void library.checked(at(0))
        older.answer(check(null))
        const newer = await asked.question(2)
        expect(running()).toEqual(at(0))

        newer.answer(check(at(0)))
        await allIsAnswered()
        expect(running()).toEqual(at(0))
    })

    it('a check that ends before the first answer came is not shown as running', async () => {
        void library.checked(null)
        asked.asked[0]!.answer(check(at(3)))
        ;(await asked.question(1)).answer(check(null))
        await allIsAnswered()

        expect(running()).toBeNull()
    })
})
