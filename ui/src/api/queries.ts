import { type InfiniteData, QueryClient, useInfiniteQuery, useQuery } from '@tanstack/vue-query'
import { computed, type Ref } from 'vue'
import { api, Problem } from './client'
import { Library } from './library'
import { Live } from './live'
import type { ItemDetail, ItemPage, Transcript } from './types'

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

export const library = new Library(queryClient)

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

/** One gist. What is known of it from the list or an earlier visit is shown at once, and it is read again each time it is opened. */
export const useItem = (id: Ref<string | undefined>) =>
    useQuery({
        queryKey: computed(() => ['item', id.value]),
        queryFn: ({ signal }) =>
            api.call<ItemDetail>('GET', `/items/${encodeURIComponent(id.value!)}`, undefined, { signal }),
        enabled: () => id.value !== undefined,
        placeholderData: () => rowOf(id.value),
    })

function rowOf(id: string | undefined): ItemDetail | undefined {
    const pages = queryClient.getQueryData<InfiniteData<ItemPage>>(['items'])?.pages ?? []
    return pages.flatMap((page) => page.items).find((item) => item.id === id)
}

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
