<script setup lang="ts">
import type { Rater } from '../state/rating'

/** Whether a tap is saved. It stands in a line that is there anyway, so that it moves nothing. */
defineProps<{ rater: Rater }>()
</script>

<template>
    <span class="saving muted small" role="status">
        <template v-if="rater.saving">Saving…</template>
        <template v-else-if="rater.justSaved">
            <svg aria-hidden="true" viewBox="0 0 16 16" width="16" height="16"><path d="M3 8.5l3.5 3.5 7-8" /></svg>
            Saved
        </template>
    </span>
</template>

<style>
.saving {
    display: inline-flex;
    flex: none;
    align-items: center;
    gap: 0.25rem;
}
.saving svg {
    fill: none;
    stroke: currentColor;
    stroke-width: 1.75;
}
</style>
