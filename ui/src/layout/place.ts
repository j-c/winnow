import { inject, type InjectionKey, onBeforeUnmount, onMounted, provide, type ShallowRef, watch } from 'vue'
import { useRoute } from 'vue-router'
import { layout, playerPlace } from './layout'

/*
 * Winnow owns every scroll position itself, and this is the only place that sets one (research R9). Browsers lose it when a page that
 * scrolls becomes a column that scrolls, and only some keep it when something changes above.
 */

type Box = { top: number; bottom: number }

/** What scrolls, seen from its upper edge. Blocks stand under each other. */
export interface View<Block> {
    /** What the heights of the blocks depend on; null while none of it is on the screen. */
    readonly shape: string | null
    /** What it scrolls in at the moment, to tell one from another. */
    readonly scroller: unknown
    /** How far down the screen its upper edge is. */
    readonly edge: number
    /** How much of it can be seen at once. */
    readonly height: number
    readonly scrolledTo: number
    scrollTo(position: number): void
    blocks(): ArrayLike<Block>
    /** Null when it is not there any more. */
    box(block: Block): Box | null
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

/** What whoever uses a place may want to know of it. */
export type Told = {
    /** Each time that the owner has scrolled, and not when Winnow has, or a browser that changes its window. */
    scrolledByOwner?: () => void
    /** The place was found again in another shape, for example after a phone was turned. */
    foundAgain?: () => void
}

type Mark<Block> = { block: Block | null; isField: boolean; offset: number; scrolledTo: number }

/** Knows which block is being read, and keeps it where it is. */
export class Place<Block> {
    /** `block` is null at the top, where one sees what comes in. */
    #mark: Mark<Block> = { block: null, isField: false, offset: 0, scrolledTo: 0 }
    /** The shape that the mark was made in. Until the place is found again in a new one, scrolling is not the owner's. */
    #shape: string | null = null
    #scroller: unknown = null
    #turn = 0
    #isLooking = false
    /** The last shape that the place was found in. */
    #known: string | null = null
    /** Counts the changes of the window, until the last one is over. */
    #changes = 0
    #isScrollDue = false

    constructor(
        private readonly view: View<Block>,
        private readonly settled: Settle = settle,
        private readonly told: Told = {},
    ) {}

    /** The block that is being read; null at the top. */
    get current(): Block | null {
        return this.#mark.block
    }

    scrolled(): void {
        if (this.view.shape === null || this.view.shape !== this.#shape) return
        const isByOwner = this.view.scrolledTo !== this.#mark.scrolledTo // what Winnow scrolls is in the mark already
        this.#takeBackShift()
        this.#remember()
        if (!isByOwner) return
        if (this.#changes > 0) this.#isScrollDue = true
        else this.told.scrolledByOwner?.()
    }

    /**
     * The window has another size. Browsers scroll by themselves then, and may say so before the new layout is there. An owner who scrolls can
     * cause it too, because the address bar of a phone goes away. So a scroll is told when it is over, unless the place is still looked for.
     */
    async windowResized(): Promise<void> {
        const change = ++this.#changes
        let frames = 0
        await this.settled(() => ++frames > 1)
        if (change !== this.#changes) return
        const isDue = this.#isScrollDue
        this.#changes = 0
        this.#isScrollDue = false
        if (isDue && this.view.shape !== null && this.view.shape === this.#shape) this.told.scrolledByOwner?.()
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

    /**
     * Another page may have hidden it, or it may be back. Browsers say only once in each frame what has another size, and nothing at all when
     * both were in the same one. Then the jump to the top that a short page causes would look as if the owner had scrolled.
     */
    pageChanged(): void {
        if (this.view.shape !== this.#shape) this.resized()
    }

    /** Brings a block to this distance from the edge, or as near as possible. */
    async goTo(block: Block, offset: number): Promise<void> {
        this.#mark = { block, isField: false, offset, scrolledTo: this.view.scrolledTo }
        this.#shape = null
        await this.#find()
    }

    /** Whether at least a part of it can be seen. What only touches an edge cannot, and browsers round. */
    isInSight(block: Block): boolean {
        const box = this.view.box(block)
        return box !== null && box.bottom >= 1 && box.top <= this.view.height - 1
    }

    /** Moves as little as needed to have the whole block in sight, or its beginning if it does not fit. */
    async show(block: Block): Promise<void> {
        const box = this.view.box(block)
        if (box === null) return
        const offset = this.#whole(box, box.top)
        if (Math.abs(offset - box.top) >= 1) await this.goTo(block, offset)
    }

    /**
     * Moves nothing as long as the block and all up to `last` after it are in sight. Otherwise the block goes to the edge, so that the text
     * stands still again for as long as possible (specs/007-marked-points/research.md, R6).
     */
    async showAhead(block: Block, last: Block): Promise<void> {
        const [box, end] = [this.view.box(block), this.view.box(last)]
        if (box === null || end === null || (box.top > -1 && end.bottom < this.view.height + 1)) return
        await this.goTo(block, 0)
    }

    /** The nearest distance from the edge to this one at which all of it can be seen, or else its beginning. */
    #whole({ top, bottom }: Box, offset: number): number {
        return Math.max(0, Math.min(offset, this.view.height - (bottom - top)))
    }

    /**
     * The owner goes on with the keyboard. The browser brings into sight what gets the focus, and holding a place that is still looked for would
     * undo that. On a slow computer that can take a while.
     */
    letGo(): void {
        if (!this.#isLooking || this.view.shape === null) return
        this.#turn++
        this.#isLooking = false
        this.#stay()
        this.#settleHere()
    }

    async goToTop(): Promise<void> {
        this.#mark = { block: null, isField: false, offset: 0, scrolledTo: 0 }
        this.#shape = null
        if (this.view.shape === null) return // something else may scroll there now, and it is found when this is back
        await this.#find()
    }

    /**
     * Keeps something at its height on the screen while a change moves the edge, as when the docked player of a phone comes or goes.
     * @param given What matters. If it would not be whole there, it is moved as little as needed. Null for the first block that begins in
     * sight and can stand there afterwards: near the top, one above the picture that comes back cannot. At the top itself one sees the top.
     * @param change Done when what it changes is on the page.
     */
    async keepOnScreen(given: Block | null, change: () => Promise<unknown>): Promise<void> {
        const { view } = this
        const isAtTop = given === null && view.scrolledTo <= 0
        const blocks = given !== null ? [given] : isAtTop ? [] : this.#beginInSight()
        const heights = blocks.map((block) => view.edge + (view.box(block)?.top ?? 0))
        if (isAtTop) this.#mark = { block: null, isField: false, offset: 0, scrolledTo: 0 }
        this.#shape = null // what moves now was not scrolled by the owner
        await change()
        if (view.shape === null) return
        const there = blocks
            .map((block, n) => ({ block, box: view.box(block), offset: heights[n]! - view.edge }))
            .filter(({ box }) => box !== null)
        const kept = there.find(({ box, offset }) => view.scrolledTo + box!.top - offset > -1) ?? there[0]
        if (kept === undefined) return this.#find()
        const { block, box, offset } = kept
        await this.goTo(block, given === null ? Math.max(0, offset) : this.#whole(box!, offset))
    }

    #beginInSight(): Block[] {
        const { view } = this
        const blocks = view.blocks()
        const found: Block[] = []
        for (let n = this.#firstInSight(blocks); n < blocks.length; n++) {
            const { top } = view.box(blocks[n]!)!
            if (top >= view.height) break
            if (top > -1) found.push(blocks[n]!) // browsers round where something stands
        }
        return found
    }

    #firstInSight(blocks: ArrayLike<Block>): number {
        return firstBelow(blocks.length, (n) => this.view.box(blocks[n]!)!.bottom, 0)
    }

    async #find(): Promise<void> {
        const turn = ++this.#turn
        this.#isLooking = this.#mark.block !== null
        if (this.#mark.block !== null) {
            this.#shape = null // also the old one can be back before the place is found
            await this.settled(
                () => turn !== this.#turn || this.view.shape === null || this.#putBack(this.#offsetInSight()),
            )
            if (turn !== this.#turn) return
            this.#isLooking = false
            if (this.view.shape !== null) this.#stay()
        } else if (this.#shape !== null && this.view.scroller === this.#scroller) {
            // Another width does not move the top, so whoever is not there any more has scrolled.
            this.#remember()
        } else {
            // The top does not depend on any height. Holding it for some frames would undo what the owner already scrolls.
            this.#putBack()
        }
        const isAnother = this.#known !== null && this.view.shape !== null && this.view.shape !== this.#known
        this.#settleHere()
        if (isAnother) this.told.foundAgain?.()
    }

    #settleHere(): void {
        this.#shape = this.view.shape
        this.#scroller = this.view.scroller
        this.#known = this.#shape ?? this.#known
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
        const block = view.field ?? (isAtTop ? null : (blocks[this.#firstInSight(blocks)] ?? null))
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
    /** On a phone the docked player is part of the edge, and then the text ends under it. */
    get edge(): number {
        const { scroller } = this
        if (scroller !== document.scrollingElement) return scroller.getBoundingClientRect().top
        const docked = playerPlace.value === 'docked' ? document.querySelector('.video-column') : null
        const box = docked?.getBoundingClientRect()
        return box?.height ? box.bottom : (document.querySelector('.bar')?.getBoundingClientRect().bottom ?? 0)
    }
    get height(): number {
        const { scroller } = this
        const end = scroller === document.scrollingElement ? innerHeight : scroller.getBoundingClientRect().bottom
        return Math.min(innerHeight, end) - this.edge
    }
    get shape(): string | null {
        const width = this.root.value?.clientWidth ?? 0
        return width === 0 ? null : `${layout.value} ${playerPlace.value} ${width}`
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
        return { top: top - this.edge, bottom: bottom - this.edge }
    }
    get field(): Element | null {
        const field = document.activeElement
        if (!field?.matches('textarea') || !this.root.value?.contains(field)) return null
        const { top, bottom } = field.getBoundingClientRect()
        return bottom > this.edge && top < innerHeight ? field : null
    }
    /** Where a block stands that is in the middle of what can be seen. */
    middleFor(block: Element): number {
        return Math.max(0, (this.height - block.getBoundingClientRect().height) / 2)
    }
}

export type KeptPlace = {
    /** Brings a block to the middle of what can be seen. */
    goTo: (block: Element) => Promise<void>
    /** Brings a block to the edge, with what comes after it below. */
    goToStartOf: (block: Element) => Promise<void>
    current: () => Element | null
} & Pick<Place<Element>, 'goToTop' | 'isInSight' | 'show' | 'showAhead' | 'keepOnScreen'>
const key: InjectionKey<KeptPlace> = Symbol('place')

/**
 * Keeps the place in `root`, from the top on: when something changes above, when the layout changes, and after it was hidden. The parts in
 * it can go to one of their blocks with `usePlace`.
 * @param blocks Selector for what can be read at the edge, from top to bottom and not inside each other.
 */
export function keepPlace(root: Readonly<ShallowRef<HTMLElement | null>>, blocks: string, told?: Told): KeptPlace {
    const view = new ElementView(root, blocks)
    const place = new Place<Element>(view, settle, told)
    const onResize = () => void place.windowResized()
    const onScroll = (event: Event) => {
        if (event.target === view.scroller || event.target === document) place.scrolled()
    }
    let isTabbing = false
    const onKey = (event: KeyboardEvent) => {
        isTabbing = event.type === 'keydown' && event.key === 'Tab'
        if (isTabbing) place.letGo()
    }
    /**
     * Firefox does not scroll for what gets the focus as long as a good part of it can be seen, and then the rest stays behind the docked
     * player. Only for the Tab key: where Winnow itself sets the focus, it has its own idea of where to be.
     */
    const onFocus = ({ target }: FocusEvent) => {
        if (
            isTabbing &&
            playerPlace.value === 'docked' &&
            target instanceof Element &&
            target.matches(':focus-visible')
        )
            target.scrollIntoView({ block: 'nearest' })
        place.scrolled()
    }
    const observer = new ResizeObserver(() => place.resized())
    // A page with one column may be as wide in the next layout, and then nothing in it is resized.
    watch([layout, playerPlace], () => place.resized(), { flush: 'post' })
    const route = useRoute()
    watch(
        () => route.path,
        () => place.pageChanged(),
        { flush: 'post' },
    )
    onMounted(() => {
        place.resized() // before one can scroll
        // Scrolling does not bubble, but it can be caught on its way down, whichever part it is that scrolls in this layout.
        document.addEventListener('scroll', onScroll, { capture: true, passive: true })
        for (const name of ['keydown', 'keyup'] as const) document.addEventListener(name, onKey, { capture: true })
        window.addEventListener('resize', onResize)
        observer.observe(root.value!)
        // Whoever begins or ends to type may not have scrolled.
        root.value!.addEventListener('focusin', onFocus)
        root.value!.addEventListener('focusout', () => place.scrolled())
    })
    onBeforeUnmount(() => {
        document.removeEventListener('scroll', onScroll, { capture: true })
        for (const name of ['keydown', 'keyup'] as const) document.removeEventListener(name, onKey, { capture: true })
        window.removeEventListener('resize', onResize)
        observer.disconnect()
    })
    const kept: KeptPlace = {
        goTo: (block) => place.goTo(block, view.middleFor(block)),
        goToStartOf: (block) => place.goTo(block, 0),
        current: () => place.current,
        goToTop: () => place.goToTop(),
        isInSight: (block) => place.isInSight(block),
        show: (block) => place.show(block),
        showAhead: (block, last) => place.showAhead(block, last),
        keepOnScreen: (given, change) => place.keepOnScreen(given, change),
    }
    provide(key, kept)
    return kept
}

export const usePlace = (): KeptPlace => inject(key)!
