<script setup lang="ts">
import { computed, useTemplateRef, watch } from 'vue'
import { useList } from '../api/queries'
import { layout } from '../layout/layout'
import { keepPlace } from '../layout/place'
import Failed from '../parts/Failed.vue'
import Loading from '../parts/Loading.vue'
import LibraryRow from './LibraryRow.vue'
import LibrarySearch from './LibrarySearch.vue'
import NothingFound from './NothingFound.vue'
import NothingYet from './NothingYet.vue'
import { number } from '../text/format'
import { followWithOlder } from './older'
import { search, whenAnotherListIsThere } from './search'

/** The library or what was found in it, newest first: a page on a phone, a column or a dialog elsewhere. */
defineProps<{ openId?: string | undefined }>()
const list = useList()
const { found, isWaiting, problem, askAgain, similar, hasNextPage } = list
const { error, isFetchingNextPage, isFetchNextPageError, fetchNextPage } = list
/** The exact ones, or the whole library. */
const rows = computed(() => found.value?.exact ?? list.library.rows.value)
const { data, error: libraryError, refetch } = list.library
const isEmpty = computed(() => list.library.rows.value.length === 0)

const root = useTemplateRef('root')
const searching = useTemplateRef('searching')
const place = keepPlace(root, '.row')
followWithOlder(useTemplateRef('end'), list)

/**
 * On a phone the field for a link stands above the list, one move of the finger away. Whoever searches has the search directly under the bar,
 * and everybody else sees that field.
 */
function goToStart() {
    const isSearching = search.isSet || search.isFiltering || root.value?.querySelector('.search :focus') != null
    return layout.value === 'phone' && isSearching ? place.goToStartOf(root.value!) : place.goToTop()
}
whenAnotherListIsThere(isWaiting, goToStart)

// They are below what is on the screen, and the button is gone. So the focus goes to where they begin.
const similarHeading = useTemplateRef('similarHeading')
let isPressed = false
function showSimilar() {
    isPressed = true
    search.wantSimilar()
}
watch(
    similarHeading,
    (heading) => {
        if (isPressed) heading?.focus({ preventScroll: true })
        isPressed = false
    },
    { flush: 'post' },
)
</script>

<template>
    <div ref="root" class="library-list">
        <LibrarySearch v-if="!isEmpty" ref="searching" :found="found" :is-waiting="isWaiting" @start="goToStart" />
        <Failed
            v-if="!data && libraryError"
            what="The library could not be loaded."
            :problem="libraryError"
            @again="refetch()"
        />
        <Loading v-else-if="!data" />
        <NothingYet v-else-if="isEmpty && layout === 'phone'" />
        <Failed v-else-if="problem" what="The search did not work." :problem="problem" @again="askAgain()" />
        <NothingFound v-else-if="found && list.rows.value.length === 0" @clear="searching?.clear()" />
        <ul v-if="!problem" aria-label="Your videos">
            <LibraryRow
                v-for="item in rows"
                :key="item.id"
                :item="item"
                :open="item.id === openId"
                :why="found?.why[item.id]"
            />
        </ul>
        <template v-if="found?.similar?.length">
            <h2 ref="similarHeading" class="similar-heading" tabindex="-1">
                {{ rows.length === 0 ? 'Nothing fits exactly. Similar spelling:' : 'Similar spelling' }}
            </h2>
            <ul aria-label="Videos with a similar spelling">
                <LibraryRow
                    v-for="item in found.similar"
                    :key="item.id"
                    :item="item"
                    :open="item.id === openId"
                    :why="found.why[item.id]"
                />
            </ul>
        </template>
        <Failed
            v-else-if="similar.problem.value"
            what="Those with a similar spelling could not be loaded."
            :problem="similar.problem.value"
            @again="similar.askAgain()"
        />
        <button
            v-else-if="found && found.number.exact > 0 && found.number.similar > 0 && !hasNextPage"
            class="similar-button"
            type="button"
            :aria-disabled="similar.isWaiting.value"
            @click="showSimilar"
        >
            Show {{ number(found.number.similar) }} with a similar spelling
        </button>
        <Failed
            v-if="isFetchNextPageError"
            what="Older gists could not be loaded."
            :problem="error"
            @again="fetchNextPage()"
        />
        <Loading v-else-if="isFetchingNextPage" />
        <div ref="end" class="library-end" aria-hidden="true"></div>
    </div>
</template>

<style>
.library-list {
    --edge: 0px; /* where the row of the search stays when one scrolls */
    position: relative;
}
[data-layout='phone'] .library-list {
    --edge: var(--bar);
}
.list-dialog .library-list {
    --edge: calc(var(--target) + 0.5rem + 1px); /* below its title */
}
/* What gets the focus is not brought into sight behind that row. */
.library-list :is(a, button, input, h2):not(.search-head *) {
    scroll-margin-top: calc(var(--edge) + 3rem + 1px);
}
.library-list > :is(.loading, .nothing-yet) {
    padding: 0.75rem 1rem;
}
/*
 * Also with one result or none, the page is long enough to bring the search to the bar. That is so whatever is set or has the focus: if the
 * page got shorter under a press, the button would be gone before the finger is.
 */
[data-layout='phone'] .library-list:has(> .search) {
    min-height: calc(100lvh - var(--bar));
}
.similar-heading {
    padding: 0.75rem 1rem 0.5rem;
    font-size: 1rem;
}
.similar-button {
    width: calc(100% - 2rem);
    margin: 0.75rem 1rem;
}
.library-end {
    position: absolute;
    bottom: 0;
    width: 1px;
    height: min(100%, 100vh);
    pointer-events: none;
}
</style>
