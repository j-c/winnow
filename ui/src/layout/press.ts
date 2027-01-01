import { readonly, ref } from 'vue'

const pressed = ref(false)

/**
 * Whether anything on the page is held down, with a mouse or a finger. Between the two ends of a press nothing that comes in may move the
 * page, or the press would hit nothing: a browser wants both on the same button.
 */
export const isPressed = readonly(pressed)

/** How long a click may take to come after its finger is gone, in milliseconds. */
const CLICK = 300

export function followPresses(): void {
    let after: ReturnType<typeof setTimeout> | undefined
    const tell = (now: boolean) => {
        clearTimeout(after)
        pressed.value = now
    }
    const endSoon = () => {
        clearTimeout(after)
        after = setTimeout(tell, CLICK, false)
    }
    document.addEventListener('pointerdown', ({ button }) => button === 0 && tell(true), { capture: true })
    document.addEventListener('click', () => tell(false)) // after what was pressed has done its work
    // Not every press ends with a click: a finger may scroll, a link may be dragged away, and after a menu of the browser nothing is told.
    for (const end of ['pointerup', 'pointercancel', 'contextmenu'])
        document.addEventListener(end, endSoon, { capture: true })
}
