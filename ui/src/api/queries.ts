import { keepPreviousData, QueryClient, useInfiniteQuery, useQuery } from '@tanstack/vue-query'
import { computed, type Ref, shallowRef, watch } from 'vue'
import { isPressed } from '../layout/press'
import { type Match, type Search, search } from '../library/search'
import { api, Problem } from './client'
import { foundKey, Library } from './library'
import { Live } from './live'
import type {
    FoundCount,
    FoundMatch,
    FoundPage,
    ItemDetail,
    ItemPage,
    ItemSummary,
    TagsFound,
    Transcript,
} from './types'

const unanswered = (reason: unknown) => reason instanceof Problem && (reason.status === 0 || reason.status >= 500)

/**
 * What was read stays until something newer comes: a live change, an own change, or a new connection. Requests do not ask the browser
 * whether it is online (it would hold them back and send them later), and a change that failed is never sent again by itself (research R7).
 */
export const queryClient = new QueryClient({
    defaultOptions: {
        queries: {
            networkMode: 'always',
            refetchOnWindowFocus: false,
            refetchOnReconnect: false,
            retry: (failures, reason) => failures < 1 && unanswered(reason),
            retryDelay: 1000,
        },
        mutations: { networkMode: 'always', retry: false },
    },
})

/** Searching is a POST, so that what is searched for is in no address. */
const find = (asked: Search | null, more: object, signal?: AbortSignal) =>
    api.call<FoundPage>('POST', '/items/search', { ...asked, ...more }, { signal })

export const library = new Library(queryClient, (asked, match, item) => find(asked, { match, item }))

export const live = new Live(
    {
        ready: () => library.readAgain(),
        item: (item) => library.changed(item),
        deleted: (id) => library.deleted(id),
        check: (running) => void library.checked(running),
    },
    {
        open: (url) => new EventSource(url),
        page: document,
        window,
        hasSession: () =>
            api.checkSession().then(
                () => true,
                (reason: unknown) => !(reason instanceof Problem && reason.status === 401),
            ),
    },
)

/** The whole library, also while something is searched for. */
export function useLibrary() {
    const query = useInfiniteQuery({
        queryKey: ['items'],
        queryFn: ({ pageParam, signal }) =>
            api.call<ItemPage>(
                'GET',
                `/items?limit=50${pageParam === null ? '' : `&cursor=${encodeURIComponent(pageParam)}`}`,
                undefined,
                { signal },
            ),
        initialPageParam: null as string | null,
        getNextPageParam: (page) => page.nextCursor,
        staleTime: Infinity,
        gcTime: Infinity,
    })
    return { ...query, rows: computed(() => query.data.value?.pages.flatMap((page) => page.items) ?? []) }
}

/** One of the two lists that were found for the search of this tab. It is forgotten as soon as nothing shows it any more. */
const useFound = (match: Match, isWanted: () => boolean) =>
    useInfiniteQuery({
        queryKey: computed(() => foundKey(search.asked, match)),
        queryFn: ({ queryKey: [, asked], pageParam: cursor, signal }) =>
            find(asked, { match, cursor, limit: 50 }, signal),
        enabled: () => search.asked !== null && isWanted(),
        initialPageParam: null as string | null,
        getNextPageParam: (page) => page.nextCursor,
        staleTime: Infinity,
        gcTime: 0,
    })

/** What a search has found, as far as it was read. */
export interface Results {
    exact: ItemSummary[]
    /** Null while they are not shown: they stand below the last of the exact ones. */
    similar: ItemSummary[] | null
    number: FoundCount
    /** By the ID of the item, why it was found, where its row does not show it. A row that has changed keeps it. */
    why: Record<string, FoundMatch>
}

/**
 * The list for what is searched for, or else the whole library. The exact ones come first, and the similar ones when there are no others or
 * when the owner wants them. While an answer is on its way everything stays as it was.
 */
export function useList() {
    const all = useLibrary()
    const exact = useFound('exact', () => true)
    const count = computed(() => exact.data.value?.pages[0]!.found)
    const hasOnlySimilar = computed(() => count.value?.exact === 0 && count.value.similar > 0)
    const wantsSimilar = computed(() => hasOnlySimilar.value || search.wantsSimilar)
    const similar = useFound('similar', () => wantsSimilar.value)

    const isOnItsWay = computed(
        () =>
            (search.asked !== null && exact.data.value === undefined && exact.error.value === null) ||
            (hasOnlySimilar.value && similar.data.value === undefined && similar.error.value === null),
    )
    /** Whether the rows are not yet those of what is searched for. An answer that comes during a press is shown after it. */
    const isWaiting = computed<boolean>((before) => isOnItsWay.value || (before === true && isPressed.value))
    /** Why there is no answer. */
    const problem = computed(() => {
        if (search.asked === null || isWaiting.value) return null
        if (exact.data.value === undefined) return exact.error.value
        return hasOnlySimilar.value && similar.data.value === undefined ? similar.error.value : null
    })

    const rowsOf = (pages: FoundPage[]) => pages.flatMap((page) => page.items)
    const now = computed<Results | null>(() => {
        const [pages, similarPages] = [exact.data.value?.pages, similar.data.value?.pages]
        if (search.asked === null || problem.value || !pages) return null
        return {
            exact: rowsOf(pages),
            similar: wantsSimilar.value && similarPages && !exact.hasNextPage.value ? rowsOf(similarPages) : null,
            // Each list counts its own.
            why: Object.assign({}, ...[...pages, ...(similarPages ?? [])].map((page) => page.matches)),
            number: { exact: pages[0]!.found.exact, similar: (similarPages ?? pages)[0]!.found.similar },
        }
    })
    const found = shallowRef<Results | null>(null)
    watch([isWaiting, now], () => !isWaiting.value && (found.value = now.value), { immediate: true, flush: 'sync' })

    /** The one that goes on at the end of the page. */
    const last = computed(() => {
        if (!found.value) return all
        return found.value.similar ? similar : exact
    })
    return {
        library: all,
        rows: computed(() => (found.value ? [...found.value.exact, ...(found.value.similar ?? [])] : all.rows.value)),
        /** Null while the rows are those of the library. */
        found,
        isWaiting,
        problem,
        askAgain: () => (exact.data.value ? similar : exact).refetch(),
        /** Those that the owner wanted below the exact ones: whether they are on their way, and why they did not come. */
        similar: {
            isWaiting: computed(() => search.wantsSimilar && similar.isLoading.value),
            problem: computed(() => (search.wantsSimilar && !similar.data.value ? similar.error.value : null)),
            askAgain: () => similar.refetch(),
        },
        hasNextPage: computed(() => last.value.hasNextPage.value),
        isFetching: computed(() => last.value.isFetching.value),
        isFetchingNextPage: computed(() => last.value.isFetchingNextPage.value),
        isFetchNextPageError: computed(() => last.value.isFetchNextPageError.value),
        error: computed(() => last.value.error.value),
        fetchNextPage: () => last.value.fetchNextPage(),
    }
}

/** Whether any gist of the library has a tag, so that there is something to choose. */
export function useHasTags() {
    const { data } = useQuery({
        queryKey: ['tags', 'any'],
        queryFn: ({ signal }) => api.call<TagsFound>('POST', '/tags/search', { limit: 1 }, { signal }),
        staleTime: Infinity,
        gcTime: 0,
    })
    return computed(() => (data.value?.total ?? 0) > 0)
}

/**
 * The most frequent tags of what the list has. Those that are there stay until the next answer.
 * @param withSimilar The list shows the similar ones as well.
 */
export const useOfferedTags = (like: Ref<string>, withSimilar: () => boolean) =>
    useQuery({
        queryKey: computed(() => ['tags', search.asked, withSimilar() ? 'all' : 'exact', like.value] as const),
        queryFn: ({ queryKey: [, asked, match, like], signal }) =>
            api.call<TagsFound>('POST', '/tags/search', { ...asked, match, like, limit: 50 }, { signal }),
        placeholderData: keepPreviousData,
        staleTime: Infinity,
        gcTime: 0,
    })

/** One gist. What is known of it from the list or an earlier visit is shown at once, and it is read again each time it is opened. */
export const useItem = (id: Ref<string | undefined>) =>
    useQuery({
        queryKey: computed(() => ['item', id.value]),
        queryFn: ({ signal }) =>
            api.call<ItemDetail>('GET', `/items/${encodeURIComponent(id.value!)}`, undefined, { signal }),
        enabled: () => id.value !== undefined,
        placeholderData: () => library.rowOf(id.value) as ItemDetail | undefined,
    })

/** Never changes once it was read, and can have thousands of lines: Vue does not look into it. */
export const useTranscript = (id: Ref<string>, wanted: Ref<boolean>) =>
    useQuery({
        queryKey: computed(() => ['transcript', id.value]),
        queryFn: ({ signal }) =>
            api.call<Transcript>('GET', `/items/${encodeURIComponent(id.value)}/transcript`, undefined, { signal }),
        enabled: wanted,
        staleTime: Infinity,
        shallow: true,
    })
