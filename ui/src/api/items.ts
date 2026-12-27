import { createRater, type Rater } from '../state/rating'
import { api, Problem } from './client'
import { library, queryClient } from './queries'
import type { ItemDetail, ItemSummary, Rating, SubmitResult } from './types'

/* What the owner does with an item. Each shows its answer in the list and in the gist at once (FR-026). */

const addressOf = (id: string) => `/items/${encodeURIComponent(id)}`
const isMissing = (reason: unknown) => reason instanceof Problem && reason.status === 404

async function call<T = void>(id: string, ...[method, path, body, options]: Parameters<typeof api.call>): Promise<T> {
    try {
        return await api.call<T>(method, addressOf(id) + path, body, options)
    } catch (reason) {
        if (isMissing(reason)) library.missed(id)
        throw reason
    }
}

export async function submit(url: string): Promise<SubmitResult> {
    let result!: SubmitResult
    await library.change(async () => (result = await api.call<SubmitResult>('POST', '/items', { url })).item)
    return result
}

export const retry = (id: string) => library.change(() => call<ItemSummary>(id, 'POST', '/retry'))

export const suggestAgain = (id: string) => library.change(() => call<ItemDetail>(id, 'POST', '/suggestion'))

/** The whole gist. The one that is shown stays until the new one is there. */
export const reprocess = (id: string) => library.change(() => call<ItemDetail>(id, 'POST', '/reprocess'))

export async function deleteItem(id: string, forgetRating: boolean): Promise<void> {
    try {
        await api.call('DELETE', `${addressOf(id)}?forgetRating=${forgetRating}`)
    } catch (reason) {
        if (!isMissing(reason)) throw reason // gone already is as good
    }
    library.deleted(id)
}

const raters = new Map<string, Rater>()

/** There is one for each gist, so that everything on the page that rates it or opens its video waits for the same requests. */
export function raterOf(id: string): Rater {
    let rater = raters.get(id)
    if (rater === undefined) {
        rater = createRater({
            saved: () => queryClient.getQueryData<ItemDetail>(['item', id])?.gist?.rating ?? null,
            put: (body) => call<Rating>(id, 'PUT', '/rating', body),
            show: (rating) =>
                library.edit(id, { ownersVerdict: rating.verdict, watched: rating.watched }, () => rating),
        })
        raters.set(id, rater)
    }
    return rater
}

export const clearRating = (id: string) =>
    raterOf(id).save(async () => {
        await call(id, 'DELETE', '/rating')
        await library.edit(id, { ownersVerdict: null }, () => null)
    })

/** At once, whatever is being saved: opening the video on a phone puts this page to sleep. */
export const markWatched = (id: string) =>
    raterOf(id).quietly(async () => {
        await call(id, 'PUT', '/watched', undefined, { keepalive: true })
        await library.edit(id, { watched: true }, (rating) => rating && { ...rating, watched: true })
    })
