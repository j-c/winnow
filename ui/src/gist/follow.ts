import { ref, shallowRef, watch } from 'vue'
import type { KeptPlace } from '../layout/place'

/** Something that has a current block while a video is open: the key points, or the lines of the transcript. */
export type Reading = {
    /** What is current, or undefined while nothing is. */
    current: () => unknown
    /** Its block. Null also when it is not drawn. */
    block: () => Element | null
    /** Has the current one in sight, and moves only for that. */
    show: () => Promise<void>
    /** Goes to it, wherever one is. */
    goTo: () => Promise<void>
    /** Its time in the video. */
    seconds: () => number
}

/**
 * Lets the text go along with the video, as long as the owner has what is current in sight (006 FR-019 to FR-021). Where two of them scroll
 * together, the text follows one, and does not change to the other because the video goes on (007 FR-023).
 * @param all What there is to follow. The first one counts more. One may not be there at times.
 */
export function useFollow(place: KeptPlace, all: readonly (() => Reading | null | undefined)[]) {
    /** The one that is followed; null while none is in sight. */
    const followed = shallowRef<(typeof all)[number] | null>(null)
    /** Where "Back to now" leads. */
    let last = all[0]!
    /** The time of what "Back to now" leads to; null while it is not needed. */
    const away = ref<number | null>(null)

    /** Asks anew which one is in sight: after the owner has scrolled, for example. */
    function look(): void {
        const there = all.filter((one) => one()?.block())
        followed.value = there.find((one) => place.isInSight(one()!.block()!)) ?? null
        if (followed.value) last = followed.value
        else if (!there.includes(last)) last = there[0] ?? all[0]!
        away.value = followed.value === null && there.length > 0 ? last()!.seconds() : null
    }

    /** Goes on with the one that is followed. Another one may have come into sight by itself, if none is. */
    async function goOn(): Promise<void> {
        if (followed.value === null) look()
        else await followed.value()?.show()
    }

    for (const one of all) {
        watch(
            () => one()?.current(),
            (now) => {
                if (now === undefined) look()
                else if (followed.value === null || followed.value === one) void goOn()
            },
            { flush: 'post' },
        )
    }

    /** Follows the first one from now on, wherever the owner was. */
    async function start(): Promise<void> {
        followed.value = last = all[0]!
        away.value = null
        await last()?.show()
    }

    /** "Back to now" */
    async function goBack(): Promise<void> {
        const reading = last()!
        reading.block()!.querySelector('a')!.focus({ preventScroll: true }) // the button goes away
        followed.value = last
        away.value = null
        await reading.goTo()
    }

    return { away, look, goOn, start, goBack }
}
