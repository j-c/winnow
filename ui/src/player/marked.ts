import type { Gist } from '../api/types'
import { toRead } from '../gist/moment'
import { early } from './playback'

/*
 * Which parts of a video are marked as worth jumping to, and how long they take: rules without a player
 * (specs/007-marked-points/data-model.md). All times are in seconds.
 */

/** The stretch of the video that a mark stands for. Without an end it ends with the video. */
export type Part = { readonly start: number; readonly end: number | null }

/**
 * In the order of the video. A part ends at whatever comes first after it: another entry among the key points, or filler. Substance that is
 * not marked does not end it, because it often carries the point on.
 */
export function partsOf(gist: Pick<Gist, 'keyPoints' | 'additions'>): Part[] {
    const entries = toRead(gist)
    const filler = (gist.additions ?? []).filter(({ kind }) => kind === 'filler')
    const ends = [...entries, ...filler].map(({ startSeconds }) => startSeconds).sort((one, other) => one - other)
    const starts = new Set(entries.filter((entry) => entry.worthJumpingTo).map(({ startSeconds }) => startSeconds))
    return [...starts].map((start) => ({ start, end: ends.find((at) => at > start) ?? null }))
}

/** The number of the part that this time lies in, or -1. */
export function partAt(parts: readonly Part[], time: number): number {
    const n = parts.findLastIndex(({ start }) => start <= time + early)
    const end = parts[n]?.end ?? Infinity
    return time < end ? n : -1
}

/** How long all parts take together. Null when the last one ends with the video and nobody knows how long that is. */
export function lengthOf(parts: readonly Part[], videoSeconds: number | null | undefined): number | null {
    if (!videoSeconds && parts.some(({ end }) => end === null)) return null
    return parts.reduce((sum, { start, end }) => sum + Math.max(0, (end ?? videoSeconds!) - start), 0)
}

export const inWords = (seconds: number): string => (seconds < 60 ? 'under 1 min' : `${Math.round(seconds / 60)} min`)
