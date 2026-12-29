import type { Part } from '../player/marked'
import { early, type Playback } from '../player/playback'

/**
 * Which entry the video is at: the last one whose time has passed, or -1 when there is none (specs/006-video-player/data-model.md). While only
 * a part of the video plays, one that begins at its end does not count: the video only touches it (007 FR-018).
 * @param entries In the order of the video.
 */
export function currentOf(
    entries: readonly { readonly startSeconds: number }[],
    { phase, time, part }: Pick<Playback, 'phase' | 'time'> & { readonly part?: Part | null },
): number {
    if (time === null || (phase !== 'playing' && phase !== 'paused')) return -1
    const end = part?.end ?? Infinity
    return entries.findLastIndex(({ startSeconds }) => startSeconds <= time + early && startSeconds < end)
}
