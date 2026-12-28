import { ref } from 'vue'

export type Layout = 'phone' | 'tablet' | 'desktop' | 'wide'

const limits = [
    ['wide', 2400],
    ['desktop', 1280],
    ['tablet', 768],
] as const

/**
 * The layout for a window of this width (FR-010). A phone keeps its layout when it is turned: the shorter side of its screen is under
 * 600 px. The height of the window would not do, because a keyboard changes it.
 */
export function layoutOf(width: number, screen: { width: number; height: number }): Layout {
    if (Math.min(screen.width, screen.height) < 600) return 'phone'
    return limits.find(([, from]) => width >= from)?.[0] ?? 'phone'
}

/**
 * How an open player stands: at the top of its own column, or on a phone under the bar while the text scrolls below it, beside the text, or
 * above it, where it scrolls with it (specs/006-video-player/research.md, R4). From 464 px on, the docked one leaves a third of the height
 * for the text; from 308 px on, player and row are whole beside it.
 */
export type PlayerPlace = 'column' | 'docked' | 'beside' | 'above'

export function playerPlaceOf(layout: Layout, width: number, height: number, isWiderThanHigh: boolean): PlayerPlace {
    if (layout !== 'phone') return 'column'
    if (isWiderThanHigh && width >= 560 && height >= 308 && height < 600) return 'beside'
    return height >= 464 ? 'docked' : 'above'
}

/** The one place that knows the layout. Styles follow the attributes `data-layout` and `data-player` on the page. */
export const layout = ref<Layout>('phone')
export const playerPlace = ref<PlayerPlace>('docked')

const widths = [2400, 1280, 768, 560]
const heights = [600, 464, 308]
const isWide = '(orientation: landscape)'

/** The largest of these sizes that the window reaches, which says as much here as its real size. */
const reached = (side: 'width' | 'height', sizes: number[]) =>
    sizes.find((size) => matchMedia(`(min-${side}: ${size}px)`).matches) ?? 0

export function followWindow(): void {
    const update = () => {
        const [width, height] = [reached('width', widths), reached('height', heights)]
        layout.value = layoutOf(width, screen)
        playerPlace.value = playerPlaceOf(layout.value, width, height, matchMedia(isWide).matches)
        document.documentElement.dataset['layout'] = layout.value
        document.documentElement.dataset['player'] = playerPlace.value
    }
    // A query tells when its answer changes. Some browsers know the new size of the screen only some time after that of the window.
    const queries = [
        ...widths.map((size) => `(min-width: ${size}px)`),
        ...heights.map((size) => `(min-height: ${size}px)`),
        ...['(min-device-width: 600px)', '(min-device-height: 600px)', isWide],
    ]
    for (const query of queries) matchMedia(query).addEventListener('change', update)
    update()
}
