<script setup lang="ts">
import { onActivated } from 'vue'
import { useRatings } from '../api/taste'
import RatingsList from '../taste/RatingsList.vue'

/**
 * Everything the owner has rated, a group of the settings (spec 010, FR-006). It stays while the page of one rating is open (groups.ts,
 * `kept`), so that one comes back to the same rating, and then reads the ratings again.
 */
const ratings = useRatings()
let isNew = true
onActivated(() => {
    if (!isNew) void ratings.refetch()
    isNew = false
})
</script>

<template>
    <div class="settings-sections">
        <p class="muted">What you said about gists, the newest first, also about those that you deleted.</p>
        <RatingsList :query="ratings" />
    </div>
</template>
