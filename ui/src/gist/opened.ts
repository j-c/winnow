import { markWatched } from '../api/items'
import type { ItemSummary } from '../api/types'
import { player } from '../player/player'
import { clock } from '../text/format'

/**
 * What tells that a link to the video is opened: a tap, a click or Enter, and the middle button. Browsers do not tell when it is opened
 * from their own menu (FR-020). The player in Winnow pauses then, so that not two of them speak.
 */
export function useVideoOpened(itemId: () => string) {
    const opened = () => {
        player.pause()
        void markWatched(itemId())
    }
    return {
        click: opened,
        auxclick: (event: MouseEvent) => {
            if (event.button === 1) opened()
        },
    }
}

/**
 * What a press on a time does: an ordinary one plays from there in Winnow. The time stays a link to that moment on YouTube for whoever opens
 * it in another way, and for everyone when YouTube does not play the video here (specs/006-video-player/contracts/ui.md, "Times").
 */
export function useTimes(item: () => Pick<ItemSummary, 'id' | 'video'>) {
    const { click: opened, auxclick } = useVideoOpened(() => item().id)
    const isRefused = () => player.isRefused(item().id)
    return {
        isRefused,
        name: (seconds: number) => `${isRefused() ? 'Open on YouTube at' : 'Play from'} ${clock(seconds)}`,
        click: (event: MouseEvent, seconds: number) => {
            if (isRefused() || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return opened()
            event.preventDefault()
            const { id, video } = item()
            player.play({ itemId: id, videoId: video.videoId }, seconds)
        },
        auxclick,
    }
}
