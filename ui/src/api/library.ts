import type { InfiniteData, QueryClient, QueryFilters } from '@tanstack/vue-query'
import { reactive } from 'vue'
import type { CheckStatus, ItemDetail, ItemPage, ItemSummary, Rating, RunningCheck } from './types'

/** Replaces the row of an item, or puts a new one on top. One that is older than the first and not there is on a page that was not read. */
export function withItem(pages: ItemPage[], item: ItemSummary): ItemPage[] {
    if (pages.some((page) => page.items.some((i) => i.id === item.id))) {
        return pages.map((page) => ({ ...page, items: page.items.map((i) => (i.id === item.id ? item : i)) }))
    }
    const newest = pages.flatMap((page) => page.items)[0]
    const [first, ...older] = pages
    return first === undefined || (newest !== undefined && item.id < newest.id)
        ? pages
        : [{ ...first, items: [item, ...first.items] }, ...older]
}

export const withoutItem = (pages: ItemPage[], id: string): ItemPage[] =>
    pages.map((page) =>
        page.items.some((i) => i.id === id) ? { ...page, items: page.items.filter((i) => i.id !== id) } : page,
    )

type Change = { id: string; item: ItemSummary | null }

/**
 * The only place that changes the list and the gist, and always both (FR-026). An answer that was on its way while something newer came
 * in does not undo it.
 */
export class Library {
    readonly #gone = reactive(new Set<string>())
    readonly #missed = reactive(new Set<string>())
    /** What came in while something was read or sent, for each of them. */
    readonly #waiting = new Set<Change[]>()

    constructor(private readonly client: QueryClient) {
        this.#keepChangesWhileTheListIsRead()
    }

    changed(item: ItemSummary): void {
        this.#tell({ id: item.id, item })
        this.#gone.delete(item.id)
        this.#missed.delete(item.id)
        this.#show(item)
        void this.#readAnew({ queryKey: ['item', item.id] })
    }

    /** The open gist stays on the screen: with words that are not saved in it, it must not disappear by itself. */
    deleted(id: string): void {
        this.#tell({ id, item: null })
        this.#gone.add(id)
        this.#updatePages((pages) => withoutItem(pages, id))
        this.client.removeQueries({ queryKey: ['item', id], type: 'inactive' })
        this.client.removeQueries({ queryKey: ['transcript', id], type: 'inactive' })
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
        this.#updatePages((pages) =>
            pages.map((page) => ({
                ...page,
                items: page.items.map((i) => (i.id === id ? { ...i, ...summary } : i)),
            })),
        )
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
     * are applied once more.
     */
    #keepChangesWhileTheListIsRead(): void {
        const meanwhile: Change[] = []
        this.client.getQueryCache().subscribe((event) => {
            if (event.type !== 'updated' || event.query.queryKey[0] !== 'items') return
            const { action } = event
            if (action.type === 'fetch') {
                meanwhile.length = 0
                this.#waiting.add(meanwhile)
            } else if (action.type === 'error' || (action.type === 'success' && !action.manual)) {
                this.#waiting.delete(meanwhile)
                if (action.type === 'success' && meanwhile.length > 0) {
                    this.#updatePages((pages) =>
                        meanwhile.reduce(
                            (all, { id, item }) => (item ? withItem(all, item) : withoutItem(all, id)),
                            pages,
                        ),
                    )
                }
            }
        })
    }

    #tell(change: Change): void {
        for (const changes of this.#waiting) changes.push(change)
    }

    #show(item: ItemSummary): void {
        this.#updatePages((pages) => withItem(pages, item))
        this.client.setQueryData<ItemDetail>(['item', item.id], (old) => old && { ...old, ...item })
    }

    #updatePages(update: (pages: ItemPage[]) => ItemPage[]): void {
        this.client.setQueryData<InfiniteData<ItemPage>>(
            ['items'],
            (old) => old && { ...old, pages: update(old.pages) },
        )
    }
}
