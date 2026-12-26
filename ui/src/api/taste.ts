import { useInfiniteQuery, useQuery } from '@tanstack/vue-query'
import { computed, type Ref } from 'vue'
import { api } from './client'
import { createRater, type Rater } from '../state/rating'
import { number } from '../text/format'
import { library, queryClient } from './queries'
import type { CheckStatus, Description, Rating, RatingPage } from './types'

/* What Winnow knows about the owner's taste, and what the owner does with it. */

const descriptionKey = ['taste', 'description']
const ratingsKey = ['taste', 'ratings']
const checkKey = ['taste', 'check']
const addressOf = (ratingId: string) => `/taste/ratings/${encodeURIComponent(ratingId)}`

/** Longer ones are refused. */
export const longestDescription = 4000

export const useDescription = () =>
    useQuery({
        queryKey: descriptionKey,
        queryFn: ({ signal }) => api.call<Description>('GET', '/taste/description', undefined, { signal }),
    })

export async function saveDescription(text: string): Promise<void> {
    if (text.trim() === '') {
        throw new Error(
            'An empty description says nothing about what is worth your time. Write something, or go back to the default.',
        )
    }
    if (text.trim().length > longestDescription) {
        throw new Error(`That is too long: at most ${number(longestDescription)} characters.`)
    }
    const saved = await api.call<Description>('PUT', '/taste/description', { text })
    await queryClient.cancelQueries({ queryKey: descriptionKey }) // a read that is on its way may be older
    queryClient.setQueryData(descriptionKey, saved)
}

export async function resetDescription(): Promise<void> {
    await api.call('DELETE', '/taste/description')
    await queryClient.invalidateQueries({ queryKey: descriptionKey })
}

export function useRatings() {
    const query = useInfiniteQuery({
        queryKey: ratingsKey,
        queryFn: ({ pageParam, signal }) =>
            api.call<RatingPage>(
                'GET',
                `/taste/ratings${pageParam === null ? '' : `?cursor=${encodeURIComponent(pageParam)}`}`,
                undefined,
                { signal },
            ),
        initialPageParam: null as string | null,
        getNextPageParam: (page) => page.nextCursor,
    })
    return {
        ...query,
        rows: computed(() => query.data.value?.pages.flatMap((page) => page.ratings) ?? []),
        total: computed(() => query.data.value?.pages.at(-1)?.total ?? 0),
    }
}

export const useRating = (id: Ref<string>) =>
    useQuery({
        queryKey: computed(() => ['taste', 'rating', id.value]),
        queryFn: ({ signal }) => api.call<Rating>('GET', addressOf(id.value), undefined, { signal }),
    })

/** For the page of one rating, which goes by the rating because its gist may be deleted. */
export function correctorOf(id: string): Rater {
    const queryKey = ['taste', 'rating', id]
    return createRater({
        saved: () => queryClient.getQueryData<Rating>(queryKey) ?? null,
        put: (body) => api.call<Rating>('PUT', addressOf(id), body),
        show: async (rating) => {
            await queryClient.cancelQueries({ queryKey }) // a read that is on its way may be older
            queryClient.setQueryData(queryKey, rating)
            ratingsHaveChanged()
        },
    })
}

export async function removeRating(id: string): Promise<void> {
    await api.call('DELETE', addressOf(id))
    ratingsHaveChanged()
}

export async function forgetRatings(): Promise<void> {
    await api.call('DELETE', '/taste/ratings')
    ratingsHaveChanged()
}

/** The library and the gists show the owner's verdict too (FR-026). */
const ratingsHaveChanged = () => library.readAgain()

export const useCheck = () =>
    useQuery({
        queryKey: checkKey,
        queryFn: ({ signal }) => api.call<CheckStatus>('GET', '/taste/check', undefined, { signal }),
    })

export async function startCheck(): Promise<void> {
    try {
        queryClient.setQueryData(checkKey, await api.call<CheckStatus>('POST', '/taste/check'))
    } finally {
        // It may have been started elsewhere, or have ended while this answer was on its way.
        void queryClient.invalidateQueries({ queryKey: checkKey })
    }
}

export async function stopCheck(): Promise<void> {
    await api.call('DELETE', '/taste/check')
    await queryClient.invalidateQueries({ queryKey: checkKey })
}
