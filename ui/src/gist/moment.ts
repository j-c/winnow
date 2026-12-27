import { ref } from 'vue'
import type { Addition, Gist, KeyPoint } from '../api/types'

/** The moment of the video that an address names: #t{seconds}. */
export function momentOf(hash: string): number | null {
    const seconds = /^#t(\d+)$/.exec(hash)?.[1]
    return seconds === undefined ? null : Number(seconds)
}

/**
 * The key points, and in their places what the suggestion marks of the rest of the video. Without that, a Skim could send the reader to
 * something that is only in a closed panel.
 */
export const toRead = ({ keyPoints, additions }: Pick<Gist, 'keyPoints' | 'additions'>): (KeyPoint | Addition)[] =>
    [...keyPoints, ...(additions ?? []).filter((part) => part.worthJumpingTo)].sort(
        (one, other) => one.startSeconds - other.startSeconds,
    )

/**
 * The moment that the transcript has to go to, until it has gone there. It is asked for by an address or by a link of a key point, and not
 * by a change of the layout, which must leave the place as it is.
 */
export const wantedMoment = ref<number | null>(null)

/** Whether the focus goes there as well. It does when the owner asked for it, and stays when only the layout has changed. */
export const takesFocus = ref(true)
