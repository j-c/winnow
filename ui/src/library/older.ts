import { onBeforeUnmount, onMounted, type Ref, type ShallowRef, watch } from 'vue'

/** A list that is read in pages. */
type Pages = Record<
    'hasNextPage' | 'isFetching' | 'isFetchingNextPage' | 'isFetchNextPageError',
    Readonly<Ref<boolean>>
> & {
    rows: Readonly<Ref<unknown[]>>
    fetchNextPage: () => Promise<unknown>
}

/**
 * Has older items follow when the end of the list comes near.
 * @param end An invisible part as high as a screen, at the end of the list.
 */
export function followWithOlder(end: Readonly<ShallowRef<HTMLElement | null>>, list: Pages) {
    let watching: IntersectionObserver
    onMounted(() => {
        watching = new IntersectionObserver((changes) => {
            const isNear = changes.at(-1)!.isIntersecting
            if (isNear && list.hasNextPage.value && !list.isFetchingNextPage.value) void list.fetchNextPage()
        })
        watching.observe(end.value!)
    })
    onBeforeUnmount(() => watching.disconnect())
    watch(
        [list.rows, list.isFetching],
        () => {
            // It only tells about changes, and after a short page the end is still near. A page that failed waits for the owner.
            if (list.isFetching.value || list.isFetchNextPageError.value || !end.value) return
            watching.unobserve(end.value)
            watching.observe(end.value)
        },
        { flush: 'post' },
    )
}
