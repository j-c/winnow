import { markWatched } from '../api/items'

/**
 * What tells that a link to the video is opened: a tap, a click or Enter, and the middle button. Browsers do not tell when it is opened
 * from their own menu (FR-020).
 */
export function useVideoOpened(itemId: () => string) {
    const opened = () => void markWatched(itemId())
    return {
        click: opened,
        auxclick: (event: MouseEvent) => {
            if (event.button === 1) opened()
        },
    }
}
