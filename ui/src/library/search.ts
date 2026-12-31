import { computed, type Ref, ref, shallowRef, watch } from 'vue'
import type { Verdict } from '../api/types'
import { verdicts } from '../text/format'

/** As many characters as the server reads. */
export const MOST = 1000

/** After a letter the next one usually follows, so this many milliseconds pass before the server is asked. */
export const PAUSE = 150

/** What the server is asked for. It is replaced and never changed. */
export interface Search {
    readonly words: string
    /** One of them is enough. None: whatever the verdict. */
    readonly verdicts: readonly Verdict[]
    /** All of them are needed. In the order in which they were chosen. */
    readonly tags: readonly string[]
    /** Only gists without tags. Never together with tags. */
    readonly untagged: boolean
}

/** Under which the search is kept in its tab. */
export const KEPT = 'winnow.search'

/** Which of the two lists that a search finds. None of what is in one is in the other. */
export type Match = 'exact' | 'similar'

/** What was kept, or null when it cannot be read, for example because it is from an older version. */
function read(kept: string | null | undefined): (Search & { similar: boolean }) | null {
    const isText = (value: unknown) => typeof value === 'string'
    try {
        const { words, verdicts: some, tags, untagged, similar } = JSON.parse(kept ?? '')
        const isWhole =
            isText(words) &&
            Array.isArray(some) &&
            some.every((verdict) => verdicts.includes(verdict)) &&
            Array.isArray(tags) &&
            tags.every(isText) &&
            typeof untagged === 'boolean' &&
            typeof similar === 'boolean'
        return isWhole ? { words, verdicts: some, tags, untagged, similar } : null
    } catch {
        return null
    }
}

const isSame = (one: Search | null, other: Search | null) => JSON.stringify(one) === JSON.stringify(other)

/**
 * What the owner searches for in this tab (specs/009-library-search/data-model.md). The list, the dialog and the strip all show it. Whether a
 * gist fits is not decided here: only the server knows.
 */
export class TabSearch {
    readonly #words = ref('')
    readonly #verdicts = shallowRef<readonly Verdict[]>([])
    readonly #tags = shallowRef<readonly string[]>([])
    readonly #untagged = ref(false)
    readonly #asked = shallowRef<Search | null>(null)
    readonly #wantsSimilar = ref(false)
    readonly #isFiltering = ref(false)
    #waiting: ReturnType<typeof setTimeout> | undefined

    /** @param tab Keeps the search while the page is loaded again. Null where the browser does not allow it. */
    constructor(private readonly tab: Pick<Storage, 'getItem' | 'setItem' | 'removeItem'> | null) {
        const kept = read(tab?.getItem(KEPT))
        if (kept === null) return
        this.#words.value = kept.words.slice(0, MOST)
        this.#verdicts.value = kept.verdicts
        this.#tags.value = kept.tags
        this.#untagged.value = kept.untagged && kept.tags.length === 0
        this.#ask()
        if (kept.similar) this.wantSimilar()
    }

    /** As they were typed. */
    get words(): string {
        return this.#words.value
    }
    set words(typed: string) {
        this.#words.value = typed.slice(0, MOST).replace(/[\uD800-\uDBFF]$/, '') // half a character cannot be sent
        if (this.isSet) this.#askAfter(PAUSE)
        else this.#ask()
    }

    get verdicts(): readonly Verdict[] {
        return this.#verdicts.value
    }

    /** Chooses a verdict, or takes it away again. */
    toggle(verdict: Verdict): void {
        this.#verdicts.value = verdicts.filter((v) => this.verdicts.includes(v) !== (v === verdict))
        this.#ask()
    }

    get tags(): readonly string[] {
        return this.#tags.value
    }

    /** Chooses a tag, or takes it away again. */
    toggleTag(name: string): void {
        this.#tags.value = this.tags.includes(name) ? this.tags.filter((tag) => tag !== name) : [...this.tags, name]
        this.#untagged.value = false
        this.#ask()
    }

    get untagged(): boolean {
        return this.#untagged.value
    }

    toggleUntagged(): void {
        this.#untagged.value = !this.untagged
        this.#tags.value = []
        this.#ask()
    }

    /** What is set at this moment, also while the next letter is waited for. Null when there is nothing that a gist has to fit. */
    readonly #wanted = computed<Search | null>(() => {
        const words = /[\p{L}\p{N}]/u.test(this.words) ? this.words.trim() : '' // marks alone are nothing to search for
        const { verdicts, tags, untagged } = this
        return words === '' && verdicts.length === 0 && tags.length === 0 && !untagged
            ? null
            : { words, verdicts, tags, untagged }
    })
    get wanted(): Search | null {
        return this.#wanted.value
    }

    get isSet(): boolean {
        return this.wanted !== null
    }

    /** What the list has to show. Null for the whole library. */
    get asked(): Search | null {
        return this.#asked.value
    }

    /** Whether the owner wants to see those with a similar spelling below the exact ones. Until the search changes. */
    get wantsSimilar(): boolean {
        return this.#wantsSimilar.value
    }
    wantSimilar(): void {
        this.#wantsSimilar.value = this.asked !== null
        this.#keep()
    }

    /** Whether the verdicts and tags to choose from are open. Another layout has another list, and they stay open in it. */
    get isFiltering(): boolean {
        return this.#isFiltering.value
    }
    set isFiltering(isIt: boolean) {
        this.#isFiltering.value = isIt
    }

    /** Everything at once. */
    clear(): void {
        this.#words.value = ''
        this.#verdicts.value = []
        this.#tags.value = []
        this.#untagged.value = false
        this.#ask()
    }

    /** The library is there again as if nobody had searched. A video that was added is to be seen in it. */
    end(): void {
        this.clear()
        this.#isFiltering.value = false
    }

    #askAfter(pause: number): void {
        clearTimeout(this.#waiting)
        this.#waiting = setTimeout(() => this.#ask(), pause)
    }

    #ask(): void {
        clearTimeout(this.#waiting)
        if (isSame(this.wanted, this.asked)) return
        this.#asked.value = this.wanted
        this.#wantsSimilar.value = false
        this.#keep()
    }

    #keep(): void {
        if (this.asked) this.tab?.setItem(KEPT, JSON.stringify({ ...this.asked, similar: this.wantsSimilar }))
        else this.tab?.removeItem(KEPT)
    }
}

function thisTab(): Storage | null {
    try {
        return sessionStorage
    } catch {
        return null
    }
}

export const search = new TabSearch(thisTab())

/** Another search has another list. It is there when its answer is, and until then nothing moves. */
export function whenAnotherListIsThere(isWaiting: Ref<boolean>, run: () => unknown): void {
    watch(
        () => ({ asked: search.asked, isWaiting: isWaiting.value }),
        (now, before) => {
            if (!now.isWaiting && (before.isWaiting || now.asked !== before.asked)) run()
        },
        { flush: 'post' },
    )
}
