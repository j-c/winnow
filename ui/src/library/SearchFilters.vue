<script setup lang="ts">
import { useHasTags } from '../api/queries'
import { verdicts, verdictWord } from '../text/format'
import { search } from './search'
import TagChoice from './TagChoice.vue'

/** What the list can be narrowed to beside words: the verdicts and the tags. They are only there while the owner wants them. */
defineProps<{ withSimilar: boolean }>()
const hasTags = useHasTags()
</script>

<template>
    <div class="search-filters">
        <div class="search-verdicts" role="group" aria-label="Verdict">
            <button
                v-for="verdict in verdicts"
                :key="verdict"
                type="button"
                :aria-pressed="search.verdicts.includes(verdict)"
                @click="search.toggle(verdict)"
            >
                <span class="face">{{ verdictWord(verdict) }}</span>
            </button>
        </div>
        <TagChoice v-if="hasTags" :with-similar="withSimilar" />
    </div>
</template>

<style>
.search-filters {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.25rem;
    padding: 0.25rem 1rem;
    border-bottom: 1px solid var(--wn-line);
}
/* One control with three parts, whose edges lie on each other. */
.search-verdicts {
    display: flex;
}
.search-verdicts button + button {
    margin-left: -1px;
}
.search-verdicts .face {
    padding-inline: 0.75rem;
    border-radius: 0;
}
.search-verdicts button:first-child .face {
    border-radius: 0.5rem 0 0 0.5rem;
}
.search-verdicts button:last-child .face {
    border-radius: 0 0.5rem 0.5rem 0;
}
.search-verdicts button:is(:hover, :focus-visible) {
    position: relative;
    z-index: 1; /* its whole edge can be seen */
}
</style>
