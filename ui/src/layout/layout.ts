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

/** The one place that knows the layout. Styles follow the attribute `data-layout` on the page. */
export const layout = ref<Layout>('phone')

export function followWindow(): void {
    const update = () => {
        const width = limits.find(([, from]) => matchMedia(`(min-width: ${from}px)`).matches)?.[1] ?? 0
        layout.value = layoutOf(width, screen)
        document.documentElement.dataset['layout'] = layout.value
    }
    // A query tells when its answer changes. Some browsers know the new size of the screen only some time after that of the window.
    const borders = [...limits.map(([, from]) => `width: ${from}px`), 'device-width: 600px', 'device-height: 600px']
    for (const border of borders) matchMedia(`(min-${border})`).addEventListener('change', update)
    update()
}
