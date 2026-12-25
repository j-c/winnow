import { ref } from 'vue'

/** The moment of the video that an address names: #t{seconds}. */
export function momentOf(hash: string): number | null {
    const seconds = /^#t(\d+)$/.exec(hash)?.[1]
    return seconds === undefined ? null : Number(seconds)
}

/**
 * The moment that the transcript has to go to, until it has gone there. It is asked for by an address or by a link of a key point, and not
 * by a change of the layout, which must leave the place as it is.
 */
export const wantedMoment = ref<number | null>(null)

/** Whether the focus goes there as well. It does when the owner asked for it, and stays when only the layout has changed. */
export const takesFocus = ref(true)
