import { inject, type InjectionKey, onBeforeUnmount, onMounted, provide, type ShallowRef, watch } from 'vue'
import { layout } from './layout'

/*
 * Winnow owns every scroll position itself, and this is the only place that sets one (research R9). Browsers lose it when a page that
 * scrolls becomes a column that scrolls, and only some keep it when something changes above.
 */

/** What scrolls, seen from its upper edge. Blocks stand under each other. */
export interface View<Block> {
    /** What the heights of the blocks depend on; null while none of it is on the screen. */
    readonly shape: string | null
    /** What it scrolls in at the moment, to tell one from another. */
    readonly scroller: unknown
    /** How much of it can be seen at once. */
    readonly height: number
    readonly scrolledTo: number
    scrollTo(position: number): void
    blocks(): ArrayLike<Block>
    /** Null when it is not there any more. */
    box(block: Block): { top: number; bottom: number } | null
    /** The field that is being typed in, when it can be seen. */
    readonly field: Block | null
}

/** The number of the first block that ends below the edge. */
export function firstBelow(count: number, bottomOf: (n: number) => number, edge: number): number {
    let [from, to] = [0, count]
    while (from < to) {
        const middle = (from + to) >> 1
        if (bottomOf(middle) > edge) to = middle
        else from = middle + 1
    }
    return from
}

/** Browsers round where one has scrolled to. What it should be counts then, or the parts of a pixel would add up. */
const near = (seen: number, should: number): number => (Math.abs(seen - should) < 1 ? should : seen)

type Settle = (step: () => boolean) => Promise<void>

/**
 * Does something in each frame until it had nothing to do twice in a row. Browsers go on moving things for some frames after a change:
 * what is outside the screen gets its real height only when it comes near.
 */
const settle: Settle = (step) =>
    new Promise((resolve) => {
        const next = (calm: number, left: number) => {
            const isCalm = step()
            if ((isCalm && calm >= 1) || left === 0) return resolve()
            requestAnimationFrame(() => next(isCalm ? calm + 1 : 0, left - 1))
        }
        next(0, 20)
    })

type Mark<Block> = { block: Block | null; isField: boolean; offset: number; scrolledTo: number }

/** Knows which block is being read, and keeps it where it is. */
export class Place<Block> {
    /** `block` is null at the top, where one sees what comes in. */
    #mark: Mark<Block> = { block: null, isField: false, offset: 0, scrolledTo: 0 }
    /** The shape that the mark was made in. Until the place is found again in a new one, scrolling is not the owner's. */
    #shape: string | null = null
    #scroller: unknown = null
    #turn = 0

    constructor(
        private readonly view: View<Block>,
        private readonly settled: Settle = settle,
    ) {}

    /** The block that is being read; null at the top. */
    get current(): Block | null {
        return this.#mark.block
    }

    scrolled(): void {
        if (this.view.shape === null || this.view.shape !== this.#shape) return
        this.#takeBackShift()
        this.#remember()
    }

    /** Something in it got another height, or all of it another shape. In a new shape it takes some frames until the place is found. */
    resized(): void {
        if (this.view.shape === null) this.#shape = null
        else if (this.view.shape !== this.#shape) void this.#find()
        else if (this.#mark.block !== null) {
            this.#putBack()
            this.#stay()
        }
    }

    /** Brings a block to this distance from the edge, or as near as possible. */
    async goTo(block: Block, offset: number): Promise<void> {
        this.#mark = { block, isField: false, offset, scrolledTo: this.view.scrolledTo }
        this.#shape = null
        await this.#find()
    }

    async #find(): Promise<void> {
        const turn = ++this.#turn
        if (this.#mark.block !== null) {
            await this.settled(
                () => turn !== this.#turn || this.view.shape === null || this.#putBack(this.#offsetInSight()),
            )
            if (turn !== this.#turn) return
            if (this.view.shape !== null) this.#stay()
        } else if (this.#shape !== null && this.view.scroller === this.#scroller) {
            // Another width does not move the top, so whoever is not there any more has scrolled.
            this.#remember()
        } else {
            // The top does not depend on any height. Holding it for some frames would undo what the owner already scrolls.
            this.#putBack()
        }
        this.#shape = this.view.shape
        this.#scroller = this.view.scroller
    }

    /** Where the block stands now is its place, also when it could not get to where it should be. */
    #stay(): void {
        const { block, offset } = this.#mark
        const box = block === null ? null : this.view.box(block)
        if (box === null) return
        this.#mark = { ...this.#mark, offset: near(box.top, offset), scrolledTo: this.view.scrolledTo }
    }

    /** What is read is at the edge, but the field that is typed in may be further down than a lower window reaches. */
    #offsetInSight(): number {
        const { block, isField, offset } = this.#mark
        const box = isField ? this.view.box(block!) : null
        return box === null ? offset : Math.min(offset, Math.max(0, this.view.height - (box.bottom - box.top)))
    }

    /**
     * Scrolling moves a block just as far as one scrolls. What is more than that comes from a height that changed above it, and browsers may
     * report the scroll first: Safari's engine lets a row fall back to its estimated height when Winnow has scrolled it off the screen.
     */
    #takeBackShift(): void {
        const { block, offset, scrolledTo } = this.#mark
        const box = block === null ? null : this.view.box(block)
        if (box === null || Math.abs(box.top - offset) < 1) return
        const shift = box.top - offset + (this.view.scrolledTo - scrolledTo)
        if (Math.abs(shift) >= 1) this.view.scrollTo(this.view.scrolledTo + shift)
    }

    #remember(): void {
        const { view } = this
        const blocks = view.blocks()
        const first = blocks.length > 0 ? view.box(blocks[0]!) : null
        const isAtTop = first === null || first.top >= 0
        const block =
            view.field ??
            (isAtTop ? null : (blocks[firstBelow(blocks.length, (n) => view.box(blocks[n]!)!.bottom, 0)] ?? null))
        const before = this.#mark
        const top = block === null ? 0 : view.box(block)!.top
        const offset = block === before.block ? near(top, before.offset - (view.scrolledTo - before.scrolledTo)) : top
        this.#mark = { block, isField: block !== null && block === view.field, offset, scrolledTo: view.scrolledTo }
    }

    /** Whether there was nothing to do. */
    #putBack(offset = this.#mark.offset): boolean {
        const { block, scrolledTo } = this.#mark
        const box = block === null ? null : this.view.box(block)
        const before = this.view.scrolledTo
        const to = box === null ? scrolledTo : before + box.top - offset
        if (Math.abs(to - before) < 1) return true
        this.view.scrollTo(to)
        return Math.abs(this.view.scrolledTo - before) < 1 // at the end it goes no further
    }
}

/** The page on a phone, and elsewhere the column or dialog that `root` is in. */
class ElementView implements View<Element> {
    constructor(
        private readonly root: Readonly<ShallowRef<HTMLElement | null>>,
        private readonly selector: string,
    ) {}

    get scroller(): Element {
        return (layout.value !== 'phone' && this.root.value?.closest('[data-scrolls]')) || document.scrollingElement!
    }
    get #edge(): number {
        const { scroller } = this
        const upper = scroller === document.scrollingElement ? document.querySelector('.bar') : null
        return upper === null ? scroller.getBoundingClientRect().top : upper.getBoundingClientRect().bottom
    }
    get height(): number {
        const { scroller } = this
        const end = scroller === document.scrollingElement ? innerHeight : scroller.getBoundingClientRect().bottom
        return Math.min(innerHeight, end) - this.#edge
    }
    get shape(): string | null {
        const width = this.root.value?.clientWidth ?? 0
        return width === 0 ? null : `${layout.value} ${width}`
    }
    get scrolledTo(): number {
        return this.scroller.scrollTop
    }
    scrollTo(position: number): void {
        this.scroller.scrollTop = position
    }
    blocks(): ArrayLike<Element> {
        return this.root.value?.querySelectorAll(this.selector) ?? []
    }
    box(block: Element) {
        if (!block.isConnected || !this.root.value?.contains(block)) return null
        const { top, bottom } = block.getBoundingClientRect()
        return { top: top - this.#edge, bottom: bottom - this.#edge }
    }
    get field(): Element | null {
        const field = document.activeElement
        if (!field?.matches('textarea') || !this.root.value?.contains(field)) return null
        const { top, bottom } = field.getBoundingClientRect()
        return bottom > this.#edge && top < innerHeight ? field : null
    }
    /** Where a block stands that is in the middle of what can be seen. */
    middleFor(block: Element): number {
        return Math.max(0, (this.height - block.getBoundingClientRect().height) / 2)
    }
}

export type KeptPlace = { goTo: (block: Element) => Promise<void>; current: () => Element | null }
const key: InjectionKey<KeptPlace> = Symbol('place')

/**
 * Keeps the place in `root`, from the top on: when something changes above, when the layout changes, and after it was hidden. The parts in
 * it can go to one of their blocks with `usePlace`.
 * @param blocks Selector for what can be read at the edge, from top to bottom and not inside each other.
 */
export function keepPlace(root: Readonly<ShallowRef<HTMLElement | null>>, blocks: string): KeptPlace {
    const view = new ElementView(root, blocks)
    const place = new Place<Element>(view)
    const onScroll = (event: Event) => {
        if (event.target === view.scroller || event.target === document) place.scrolled()
    }
    const observer = new ResizeObserver(() => place.resized())
    // A page with one column may be as wide in the next layout, and then nothing in it is resized.
    watch(layout, () => place.resized(), { flush: 'post' })
    onMounted(() => {
        place.resized() // before one can scroll
        // Scrolling does not bubble, but it can be caught on its way down, whichever part it is that scrolls in this layout.
        document.addEventListener('scroll', onScroll, { capture: true, passive: true })
        observer.observe(root.value!)
        // Whoever begins or ends to type may not have scrolled.
        for (const name of ['focusin', 'focusout']) root.value!.addEventListener(name, () => place.scrolled())
    })
    onBeforeUnmount(() => {
        document.removeEventListener('scroll', onScroll, { capture: true })
        observer.disconnect()
    })
    const kept = { goTo: (block: Element) => place.goTo(block, view.middleFor(block)), current: () => place.current }
    provide(key, kept)
    return kept
}

export const usePlace = (): KeptPlace => inject(key)!
