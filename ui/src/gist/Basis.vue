<script setup lang="ts">
import type { Suggestion } from '../api/types'
import { count, verdictWord } from '../text/format'

/** What the suggestion was based on (003 FR-021). */
defineProps<{ suggestion: Suggestion }>()
</script>

<template>
    <section class="basis">
        <h3>What this suggestion was based on</h3>
        <p v-if="!suggestion.withAdditions">
            It was made together with the gist, before Winnow looked at anybody's taste.
        </p>
        <template v-else>
            <p>
                The gist, what watching adds, and the description of what is worth your time{{
                    suggestion.tasteChangedSince ? ', which has changed since' : ''
                }}.
            </p>
            <template v-if="suggestion.ratingsConsidered.length > 0">
                <p>Your ratings that were considered:</p>
                <ul class="considered">
                    <li v-for="rated in suggestion.ratingsConsidered" :key="rated.id">
                        {{ verdictWord(rated.verdict) }}:
                        <RouterLink v-if="rated.itemId" :to="`/items/${rated.itemId}`">{{
                            rated.title ?? 'A gist without a title'
                        }}</RouterLink>
                        <template v-else>{{ rated.title ?? 'A gist without a title' }} (deleted)</template>
                    </li>
                </ul>
            </template>
            <p v-else-if="suggestion.ratingsRemovedSince === 0">There were no ratings of yours yet.</p>
            <p v-if="suggestion.ratingsRemovedSince > 0">
                {{ count(suggestion.ratingsRemovedSince, 'more rating') }} that you have removed since.
            </p>
        </template>
    </section>
</template>

<style>
.basis {
    display: grid;
    gap: 0.5rem;
}
.considered li {
    padding: 0.25rem 0;
}
</style>
