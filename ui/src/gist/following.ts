import type { Playback } from '../player/playback'

/** A player may stop just before the time that was asked for, and the entry before it would be the current one. */
const early = 0.5

/**
 * Which entry the video is at: the last one whose time has passed, or -1 when there is none (specs/006-video-player/data-model.md).
 * @param entries In the order of the video.
 */
export function currentOf(
    entries: readonly { readonly startSeconds: number }[],
    { phase, time }: Pick<Playback, 'phase' | 'time'>,
): number {
    if (time === null || (phase !== 'playing' && phase !== 'paused')) return -1
    return entries.findLastIndex(({ startSeconds }) => startSeconds <= time + early)
}
