import type { Layout } from '../layout/layout'

/** The most tags that the closed line shows (005 FR-012). */
const most: Record<Layout, number> = { phone: 3, tablet: 3, desktop: 4, wide: 5 }

/**
 * How many of the tags the closed line shows: as many as the layout has, one fewer until they fit, and one always. That one is cut when
 * there is no room for it.
 * @param fits Whether the line has no more than its rows with so many tags.
 */
export async function howMany(
    total: number,
    layout: Layout,
    fits: (count: number) => Promise<boolean>,
): Promise<{ shown: number; isTight: boolean }> {
    for (let count = Math.min(total, most[layout]); count > 0; count--) {
        if (await fits(count)) return { shown: count, isTight: false }
    }
    return { shown: Math.min(total, 1), isTight: total > 0 }
}

/** The number of rows that things stand in, from where each of them begins. */
export const rowsOf = (lefts: number[]): number => lefts.filter((left, n) => n === 0 || left <= lefts[n - 1]!).length
