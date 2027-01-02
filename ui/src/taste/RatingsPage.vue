<script setup lang="ts">
import { onActivated, useTemplateRef } from 'vue'
import { useRoute } from 'vue-router'
import { useRatings } from '../api/taste'
import { keepPlace } from '../layout/place'
import { useTitle } from '../title'
import RatingsList from './RatingsList.vue'

/**
 * Everything the owner has rated, `/taste/ratings` (spec 010, FR-006). Until spec 010 this list stood in the settings. The page stays
 * while that of one rating is open, so that one comes back to the same rating.
 */
const route = useRoute()
useTitle(() => (route.name === 'ratings' ? 'Your ratings' : undefined))
keepPlace(useTemplateRef('root'), '.ratings-page > :is(h1, p), .rated')

const ratings = useRatings()
let isNew = true
onActivated(() => {
    if (!isNew) void ratings.refetch()
    isNew = false
})
</script>

<template>
    <main id="content" ref="root" class="page ratings-page" tabindex="-1">
        <p class="settings-up small"><RouterLink to="/settings/taste">Back to your taste</RouterLink></p>
        <h1 tabindex="-1">Your ratings</h1>
        <p class="muted">What you said about gists, the newest first, also about those that you deleted.</p>
        <RatingsList :query="ratings" />
    </main>
</template>

<style>
.ratings-page {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 1rem;
}
</style>
