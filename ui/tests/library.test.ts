import { InfiniteQueryObserver, QueryClient, QueryObserver } from '@tanstack/vue-query'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { CheckStatus, ItemDetail, ItemPage, ItemSummary, RunningCheck } from '../src/api/types'
import { Library, withItem, withoutItem } from '../src/api/library'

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

describe('the library', () => {
    let client: QueryClient
    let library: Library
    const list = () => client.getQueryData<{ pages: ItemPage[] }>(['items'])!.pages
    const rows = () => list().flatMap((p) => p.items)
    const gist = (id: string) => client.getQueryData<ItemDetail>(['item', id])

    beforeEach(() => {
        client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
        library = new Library(client)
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
        library = new Library(client)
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
