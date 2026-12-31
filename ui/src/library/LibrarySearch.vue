<script setup lang="ts">
import { computed, nextTick, ref, useId, useTemplateRef, watch } from 'vue'
import type { Results } from '../api/queries'
import { announce } from '../layout/announce'
import { layout } from '../layout/layout'
import { found as foundWords, verdictWord } from '../text/format'
import { MOST, search } from './search'
import SearchFilters from './SearchFilters.vue'

/**
 * What is searched for, above the list, and how much was found (specs/009-library-search/contracts/ui.md). Only the row with the field is
 * always there.
 */
const props = defineProps<{ found: Results | null; isWaiting: boolean }>()
const emit = defineEmits<{
    /** The list has to be at its start, because what the owner wants to see is there. */
    start: []
}>()
const field = useTemplateRef('field')
const id = useId()

/** The place on the screen is the list's matter, so the browser does not scroll for the field. */
const focus = () => field.value?.focus({ preventScroll: true })

function empty() {
    search.words = ''
    focus()
}

const head = useTemplateRef('head')
const filterButton = useTemplateRef('filterButton')
const filters = useTemplateRef('filters')
function closeFilters() {
    search.isFiltering = false
    filterButton.value?.focus({ preventScroll: true })
}
/** Open ones may have been scrolled away. Whoever presses the button then wants to see them. */
function pressFilters() {
    const bottomOf = (part: Element | undefined) => part?.getBoundingClientRect().bottom ?? 0
    const areSeen = bottomOf(filters.value?.$el) > bottomOf(head.value!)
    search.isFiltering = !areSeen
    if (!areSeen) void nextTick(() => emit('start'))
}

/** What had the focus is gone. On a phone the field would bring the keyboard over the library that is back. */
function goOn() {
    if (layout.value === 'phone') filterButton.value?.focus({ preventScroll: true })
    else focus()
}
function clear() {
    search.clear()
    goOn()
}
defineExpose({ clear })

/** What was chosen in the filters. While they are open, the buttons of the verdicts say it already. */
const chosen = computed(() => [
    ...(search.isFiltering ? [] : search.verdicts).map((verdict) => ({
        name: verdictWord(verdict),
        label: `Remove the verdict ${verdictWord(verdict)}`,
        remove: () => search.toggle(verdict),
    })),
    ...search.tags.map((tag) => ({
        name: tag,
        label: `Remove the tag ${tag}`,
        remove: () => search.toggleTag(tag),
    })),
    ...(search.untagged
        ? [{ name: 'Without tags', label: 'Remove “Without tags”', remove: () => search.toggleUntagged() }]
        : []),
])
const hasFilters = computed(() => search.verdicts.length > 0 || search.tags.length > 0 || search.untagged)

/** Takes away one of them. The next one has the focus then, or else "Clear". */
const set = useTemplateRef('set')
async function remove(at: number) {
    chosen.value[at]!.remove()
    await nextTick()
    const left = [...(set.value?.querySelectorAll<HTMLElement>('.chosen-one, .search-clear') ?? [])]
    const next = left[at] ?? left.at(-1)
    if (next) next.focus()
    else goOn()
}

function onEscape(event: KeyboardEvent) {
    if (search.words === '') return
    event.preventDefault() // it would also close the dialog that the list may be in
    search.words = ''
}

/** The key that a phone's keyboard has for it: nothing is left to do but to see the list. */
function onEnter() {
    if (layout.value === 'phone') field.value?.blur()
}

const isLate = ref(false)
watch(
    () => props.isWaiting,
    (waits, _, stop) => {
        isLate.value = false
        if (!waits) return
        const timer = setTimeout(() => (isLate.value = true), 1000)
        stop(() => clearTimeout(timer))
    },
    { immediate: true },
)

// Said once, a second after the last change, or as soon as the answer is there. A number for each letter would only disturb.
const words = computed(() => (props.found ? foundWords(props.found.number, props.found.similar !== null) : ''))
let isDue = false
watch(
    () => search.wanted,
    (_, __, stop) => {
        isDue = false
        const timer = setTimeout(() => {
            isDue = true
            say()
        }, 1000)
        stop(() => clearTimeout(timer))
    },
)
watch(() => props.isWaiting, say)
function say() {
    if (!isDue || props.isWaiting || props.found === null) return
    isDue = false
    const { exact, similar } = props.found.number
    announce(exact + similar === 0 ? 'No gist fits this search.' : words.value)
}
</script>

<template>
    <form class="search" role="search" aria-label="Search your gists" @submit.prevent="onEnter">
        <div ref="head" class="search-head">
            <div class="search-field">
                <span class="face" aria-hidden="true"></span>
                <label class="visually-hidden" :for="id">Search your gists</label>
                <!-- Not v-model: that waits for the end of a word that a phone's keyboard is still putting together. -->
                <input
                    :id="id"
                    ref="field"
                    :value="search.words"
                    type="text"
                    inputmode="search"
                    enterkeyhint="search"
                    autocomplete="off"
                    autocapitalize="off"
                    spellcheck="false"
                    placeholder="Search your gists"
                    :maxlength="MOST"
                    @input="search.words = ($event.target as HTMLInputElement).value"
                    @keydown.escape="onEscape"
                />
                <svg class="search-icon" aria-hidden="true" viewBox="0 0 16 16" width="16" height="16">
                    <circle cx="6.75" cy="6.75" r="4.25" />
                    <path d="M10 10l4 4" />
                </svg>
                <!-- The focus never leaves the field, or a phone's keyboard would close and open again. -->
                <button
                    v-if="search.words !== ''"
                    class="search-empty"
                    type="button"
                    aria-label="Empty the field"
                    @mousedown.prevent
                    @click="empty"
                >
                    <span class="face">
                        <svg aria-hidden="true" viewBox="0 0 12 12" width="12" height="12">
                            <path d="M2 2l8 8M10 2l-8 8" />
                        </svg>
                    </span>
                </button>
            </div>
            <button
                ref="filterButton"
                class="search-filter"
                :class="{ 'has-some': hasFilters }"
                type="button"
                aria-label="Filters"
                title="Filters"
                :aria-expanded="search.isFiltering"
                :aria-controls="`${id}-filters`"
                @click="pressFilters"
            >
                <span class="face">
                    <svg aria-hidden="true" viewBox="0 0 16 16" width="16" height="16">
                        <path d="M2 5h5.5M12.5 5H14M2 11h1.5M8.5 11H14" />
                        <circle cx="10" cy="5" r="2.25" />
                        <circle cx="6" cy="11" r="2.25" />
                    </svg>
                </span>
            </button>
        </div>
        <SearchFilters
            v-if="search.isFiltering"
            :id="`${id}-filters`"
            ref="filters"
            :with-similar="!!found?.similar"
            @keydown.escape.prevent="closeFilters"
        />
        <div v-if="search.isSet" ref="set" class="search-set">
            <p class="small">{{ isLate ? 'Loading…' : words }}</p>
            <ul v-if="chosen.length > 0" class="chosen" role="list" aria-label="Chosen filters">
                <li v-for="(one, at) in chosen" :key="one.label">
                    <button class="chosen-one" type="button" :aria-label="one.label" @click="remove(at)">
                        <span class="face tag-label">
                            <span class="tag-name">{{ one.name }}</span>
                            <svg aria-hidden="true" viewBox="0 0 12 12" width="9" height="9">
                                <path d="M2 2l8 8M10 2l-8 8" />
                            </svg>
                        </span>
                    </button>
                </li>
            </ul>
            <button class="quiet small search-clear" type="button" @click="clear">Clear</button>
        </div>
    </form>
</template>

<style>
/*
 * The controls look small and are easy to hit: what can be pressed is `--target`, and what one sees of it is its `.face`. Without a touch
 * screen they are what they look like (FR-024). The form has no box of its own, so that the row can stay in sight along the whole list.
 */
.search {
    --face: 2rem;
    --words: 1rem; /* a smaller field makes an iPhone zoom in */
    display: contents;
}
@media not all and (any-pointer: coarse) {
    :is([data-layout='desktop'], [data-layout='wide']) .search {
        --target: var(--face);
        --words: 0.875rem;
    }
}
.search button {
    padding: 0;
    border: 0;
    background: none;
    color: var(--wn-text);
}
.face {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    min-width: var(--face);
    max-width: 100%;
    height: var(--face);
    border: 1px solid var(--wn-field-line);
    border-radius: 0.5rem;
    background: var(--wn-surface);
    font-size: 0.875rem;
}
.search button:hover .face {
    border-color: var(--wn-text);
}
.search button[aria-pressed='true'] .face {
    border-color: var(--wn-text);
    background: var(--wn-text);
    color: var(--wn-bg);
}
.search button:has(.face):focus-visible,
.search-field input:focus-visible {
    outline: none;
}
.search button:focus-visible .face,
.search-field:has(> input:focus-visible) > .face {
    outline: 3px solid var(--wn-now-ring);
}
.search svg {
    flex: none;
    fill: none;
    stroke: currentColor;
    stroke-width: 1.5;
    stroke-linecap: round;
}

.search-head {
    position: sticky;
    top: var(--edge);
    z-index: 2;
    display: flex;
    align-items: center;
    gap: 0.5rem;
    height: calc(3rem + 1px);
    padding-inline: 1rem;
    border-bottom: 1px solid var(--wn-line);
    background: var(--wn-bg);
}
.list-dialog .search-head {
    background: var(--wn-surface);
}
/* What one sees of a field lies behind the input, and the picture and the button lie in it. */
.search-field {
    position: relative;
    flex: 1;
    min-width: 0;
}
.search-field > .face {
    position: absolute;
    inset: calc((var(--target) - var(--face)) / 2) 0;
}
.search-field input {
    position: relative;
    display: block;
    padding: 0 0.625rem;
    border-color: transparent;
    background: none;
    font-size: var(--words);
    text-overflow: ellipsis;
}
.search-head input {
    padding-inline: 2rem;
}
.search-icon {
    position: absolute;
    top: calc(50% - 8px);
    left: 0.625rem;
    color: var(--wn-text-muted);
    pointer-events: none;
}
.search-empty {
    position: absolute;
    top: 0;
    right: calc((var(--face) - var(--target)) / 2);
}
.search .search-empty .face {
    border-color: transparent;
    background: none;
}
.search-filter {
    margin-inline: calc((var(--face) - var(--target)) / 2); /* its face ends where the rows do */
}
.search-filter .face {
    position: relative;
}
.search-filter[aria-expanded='true'] .face {
    border-color: var(--wn-text);
    background: var(--wn-line);
}
/* Something is chosen, also when the line that says what was scrolled away. */
.search-filter.has-some .face::after {
    position: absolute;
    top: -4px;
    right: -4px;
    width: 10px;
    height: 10px;
    border: 2px solid var(--wn-bg);
    border-radius: 50%;
    background: var(--wn-text);
    content: '';
}

.search-set {
    display: flex;
    align-items: center;
    gap: 0.5rem;
    padding-inline: 1rem;
    border-bottom: 1px solid var(--wn-line);
}
.search-set > p {
    flex: none;
}
.chosen {
    display: flex;
    flex-wrap: wrap;
    gap: 0 0.375rem;
    min-width: 0;
}
.chosen li {
    min-width: 0;
}
.chosen-one {
    max-width: 100%;
}
.search-clear {
    justify-content: flex-end;
    margin-left: auto;
}
@media (forced-colors: active) {
    .search button[aria-pressed='true'] .face {
        forced-color-adjust: none;
        background: Highlight;
        color: HighlightText;
    }
}
</style>
