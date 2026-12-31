import { hashKey, type InfiniteData, type QueryClient, type QueryFilters, type QueryKey } from '@tanstack/vue-query'
import { reactive } from 'vue'
import type { Match, Search } from '../library/search'
import type { CheckStatus, FoundPage, ItemDetail, ItemPage, ItemSummary, Rating, RunningCheck, Status } from './types'

const isIn = (pages: ItemPage[], id: string) => pages.some((page) => page.items.some((i) => i.id === id))

const eachRow = <Page extends ItemPage>(pages: Page[], id: string, change: (old: ItemSummary) => ItemSummary): Page[] =>
    pages.map((page) => ({ ...page, items: page.items.map((i) => (i.id === id ? change(i) : i)) }))

/** Replaces the row of an item, or puts a new one on top. One that is older than the first and not there is on a page that was not read. */
export function withItem(pages: ItemPage[], item: ItemSummary): ItemPage[] {
    if (isIn(pages, item.id)) return eachRow(pages, item.id, () => item)
    const newest = pages.flatMap((page) => page.items)[0]
    const [first, ...older] = pages
    return first === undefined || (newest !== undefined && item.id < newest.id)
        ? pages
        : [{ ...first, items: [item, ...first.items] }, ...older]
}

export const withoutItem = <Page extends ItemPage>(pages: Page[], id: string): Page[] =>
    pages.map((page) =>
        page.items.some((i) => i.id === id) ? { ...page, items: page.items.filter((i) => i.id !== id) } : page,
    )

/** The number that is shown is that of the first page. */
const counted = ([first, ...older]: FoundPage[], match: Match, by: 1 | -1): FoundPage[] => [
    { ...first!, found: { ...first!.found, [match]: first!.found[match] + by } },
    ...older,
]

const withoutFound = (pages: FoundPage[], match: Match, id: string): FoundPage[] =>
    isIn(pages, id) ? counted(withoutItem(pages, id), match, -1) : pages

/** The page that an item belongs to by its date, or -1 when it is on one that was not read yet. */
function pageFor(pages: ItemPage[], id: string): number {
    const at = pages.findIndex((page) => page.items.some((i) => i.id < id))
    return at < 0 && !pages.at(-1)?.nextCursor ? pages.length - 1 : at
}

/**
 * Puts in what was not there, at its place, and counts it.
 * @param matches Why it was found.
 */
function withFound(pages: FoundPage[], match: Match, item: ItemSummary, matches: FoundPage['matches']): FoundPage[] {
    const at = pageFor(pages, item.id)
    if (at < 0 || isIn(pages, item.id)) return pages
    const newestFirst = [...pages[at]!.items, item].sort((a, b) => (a.id < b.id ? 1 : -1))
    return counted(
        pages.with(at, { ...pages[at]!, items: newestFirst, matches: { ...pages[at]!.matches, ...matches } }),
        match,
        1,
    )
}

type Change = { id: string; item: ItemSummary | null }

/** The whole library, and what was found in it: one list of exact ones and one of similar ones for each search that is still shown. */
const [ALL, FOUND] = [['items'], ['found']]
export const foundKey = (asked: Search | null, match: Match) => ['found', asked, match] as const
const matchOf = (key: QueryKey) => key[2] as Match
const areOfOneSearch = (one: QueryKey, other: QueryKey) => hashKey([one[1]]) === hashKey([other[1]])

/**
 * The only place that changes the lists and the gist, and always all of them (FR-026). An answer that was on its way while something newer
 * came in does not undo it.
 */
export class Library {
    readonly #gone = reactive(new Set<string>())
    readonly #missed = reactive(new Set<string>())
    /** What came in while something was read or sent, for each of them. */
    readonly #waiting = new Set<Change[]>()
    /** Those of them that belong to a list that is being read. */
    readonly #reading = new Map<string, Change[]>()
    readonly #statuses = new Map<string, Status>()

    /** A video was finished or has failed. It is told once, also when no list shows it. */
    onOver: (item: ItemSummary) => void = () => {}

    /** @param find Asks the server for one item in a search. The answer is empty when it does not fit. */
    constructor(
        private readonly client: QueryClient,
        private readonly find: (asked: Search, match: Match, id: string) => Promise<FoundPage>,
    ) {
        this.#keepChangesWhileAListIsRead()
    }

    /** What the lists know of an item, to show it before the gist itself was read. */
    rowOf(id: string | undefined): ItemSummary | undefined {
        const lists = [ALL, FOUND].flatMap((queryKey) =>
            this.client.getQueriesData<InfiniteData<ItemPage>>({ queryKey }).map(([, list]) => list?.pages ?? []),
        )
        return lists
            .flat()
            .flatMap((page) => page.items)
            .find((item) => item.id === id)
    }

    changed(item: ItemSummary): void {
        this.#tell({ id: item.id, item })
        this.#gone.delete(item.id)
        this.#missed.delete(item.id)
        this.#show(item)
        void this.#readAnew({ queryKey: ['item', item.id] })
        if (item.status === 'done') this.#tagsMayDiffer()
    }

    /** The open gist stays on the screen: somebody may be reading it, so it must not disappear by itself. */
    deleted(id: string): void {
        this.#tell({ id, item: null })
        this.#gone.add(id)
        this.#statuses.delete(id)
        this.#updateLists({ id, item: null })
        this.client.removeQueries({ queryKey: ['item', id], type: 'inactive' })
        this.client.removeQueries({ queryKey: ['transcript', id], type: 'inactive' })
        this.#tagsMayDiffer()
    }

    isGone(id: string): boolean {
        return this.#gone.has(id)
    }

    /** The owner wanted something of a gist that is not there any more. From now on its page says so. */
    missed(id: string): void {
        this.#missed.add(id)
        this.deleted(id)
    }

    isMissed(id: string): boolean {
        return this.#missed.has(id)
    }

    /** Sends an own change that answers with the item, and shows it unless something newer came in meanwhile. */
    async change(send: () => Promise<ItemSummary>): Promise<ItemSummary> {
        const meanwhile: Change[] = []
        this.#waiting.add(meanwhile)
        try {
            const item = await send()
            if (!meanwhile.some((c) => c.id === item.id)) this.#show(item)
            return item
        } finally {
            this.#waiting.delete(meanwhile)
        }
    }

    /**
     * Shows an own change that did not answer with the whole item. What is just being read of the gist may be older than this answer, so it
     * is dropped and read once more.
     */
    async edit(
        id: string,
        summary: Partial<ItemSummary>,
        rating: (old: Rating | null) => Rating | null,
    ): Promise<void> {
        const key = ['item', id]
        await this.client.cancelQueries({ queryKey: key })
        const update = <Page extends ItemPage>(pages: Page[]) => eachRow(pages, id, (old) => ({ ...old, ...summary }))
        this.#update<ItemPage>(ALL, update)
        this.#update<FoundPage>(FOUND, update)
        this.client.setQueryData<ItemDetail>(
            key,
            (old) =>
                old && {
                    ...old,
                    ...summary,
                    gist: old.gist && { ...old.gist, rating: rating(old.gist.rating ?? null) },
                },
        )
        void this.client.invalidateQueries({ queryKey: key })
        this.#tagsMayDiffer()
    }

    /** How many of the found gists have which tag is only known to the server. A verdict changes it too, when one is chosen. */
    #tagsMayDiffer(): void {
        void this.#readAnew({ queryKey: ['tags'] })
    }

    /**
     * The check of the owner's taste started, went on, or ended (null). At its end there is a result to read. An answer that is on its way
     * may be older than this, so it is given up, and asked for once more.
     */
    async checked(running: RunningCheck | null): Promise<void> {
        const what = { queryKey: ['taste', 'check'] }
        const isBeingRead = this.client.isFetching(what) > 0
        await this.client.cancelQueries(what)
        this.client.setQueryData<CheckStatus>(what.queryKey, (old) => old && { ...old, running })
        if (running === null || isBeingRead) await this.client.invalidateQueries(what)
    }

    /** Reads everything that is shown again, after a connection was made. What came in before is older than the answers. */
    readAgain(): void {
        for (const changes of this.#waiting) changes.length = 0
        void this.#readAnew({ predicate: (query) => query.queryKey[0] !== 'transcript' })
    }

    /** A read that is on its way may be older than what has just come in, or never come back, so it is given up and started anew. */
    async #readAnew(what: QueryFilters): Promise<void> {
        await this.client.cancelQueries(what)
        await this.client.invalidateQueries(what)
    }

    /**
     * When pages are added or read again, the result is made from the pages as they were at the start. So changes that came in since then
     * are applied once more, to that list only.
     */
    #keepChangesWhileAListIsRead(): void {
        const end = (list: string) => {
            const meanwhile = this.#reading.get(list) ?? []
            this.#reading.delete(list)
            this.#waiting.delete(meanwhile)
            return meanwhile
        }
        this.client.getQueryCache().subscribe((event) => {
            const { queryKey, queryHash } = event.query
            if (queryKey[0] !== ALL[0] && queryKey[0] !== FOUND[0]) return
            if (event.type === 'removed') end(queryHash)
            if (event.type !== 'updated') return
            const { action } = event
            if (action.type === 'fetch') {
                end(queryHash)
                const meanwhile: Change[] = []
                this.#reading.set(queryHash, meanwhile)
                this.#waiting.add(meanwhile)
            } else if (action.type === 'error') {
                end(queryHash)
            } else if (action.type === 'success' && !action.manual) {
                for (const change of end(queryHash)) this.#updateLists(change, queryKey)
                const list = this.client.getQueryData<InfiniteData<ItemPage>>(queryKey)
                list?.pages.flatMap((page) => page.items).forEach((item) => this.#note(item))
            }
        })
    }

    #tell(change: Change): void {
        for (const changes of this.#waiting) changes.push(change)
    }

    #note(item: ItemSummary): void {
        const before = this.#statuses.get(item.id)
        this.#statuses.set(item.id, item.status)
        const isOver = item.status === 'done' || item.status === 'failed'
        if (before && before !== item.status && isOver) this.onOver(item)
    }

    #show(item: ItemSummary): void {
        this.#note(item)
        this.#updateLists({ id: item.id, item })
        this.client.setQueryData<ItemDetail>(['item', item.id], (old) => old && { ...old, ...item })
    }

    /** @param only The key of the one list to change, instead of all. */
    #updateLists({ id, item }: Change, only?: QueryKey): void {
        const isWanted = (list: QueryKey) => only === undefined || only[0] === list[0]
        if (isWanted(ALL))
            this.#update<ItemPage>(ALL, (pages) => (item ? withItem(pages, item) : withoutItem(pages, id)))
        if (!isWanted(FOUND)) return
        this.#update<FoundPage>(
            only ?? FOUND,
            (pages, key) => (item ? eachRow(pages, id, () => item) : withoutFound(pages, matchOf(key), id)),
            only !== undefined,
        )
        if (item) this.#askWhereItMayFit(id, only)
    }

    /**
     * What a found list has stays in it, also when it became an exact one among the similar ones. Whether something else fits now is known to
     * the server alone.
     */
    #askWhereItMayFit(id: string, only?: QueryKey): void {
        const lists = this.client.getQueriesData<InfiniteData<FoundPage>>({ queryKey: FOUND })
        const isShown = (key: QueryKey) =>
            lists.some(([other, list]) => list && areOfOneSearch(key, other) && isIn(list.pages, id))
        for (const [key, list] of lists) {
            const isMeant = only === undefined || hashKey(key) === hashKey(only)
            if (list && isMeant && !isShown(key) && pageFor(list.pages, id) >= 0) void this.#askWhetherItFits(id, key)
        }
    }

    async #askWhetherItFits(id: string, key: QueryKey): Promise<void> {
        const meanwhile: Change[] = []
        this.#waiting.add(meanwhile)
        const answer = await this.find(key[1] as Search, matchOf(key), id).catch(() => null) // without one, the list is as it was
        this.#waiting.delete(meanwhile)
        const item = answer?.items[0]
        if (!item || meanwhile.some((change) => change.id === id)) return // it changed again, and was asked for again
        this.#update<FoundPage>(key, (pages) => withFound(pages, matchOf(key), item, answer.matches), true)
        this.#reading.get(hashKey(key))?.push({ id, item }) // what is being read will not have it
    }

    /**
     * Changes each list whose key begins like this.
     * @param exact Only the one with this key. Without it, a search for one tag is also the beginning of one for two.
     */
    #update<Page>(queryKey: QueryKey, update: (pages: Page[], key: QueryKey) => Page[], exact = false): void {
        for (const [key, old] of this.client.getQueriesData<InfiniteData<Page>>({ queryKey, exact })) {
            if (old) this.client.setQueryData<InfiniteData<Page>>(key, { ...old, pages: update(old.pages, key) })
        }
    }
}
