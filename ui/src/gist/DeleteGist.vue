<script setup lang="ts">
import { ref } from 'vue'
import type { ItemSummary } from '../api/types'
import { nameOf } from '../text/format'
import DeleteQuestion from './DeleteQuestion.vue'

/** The bin in a row of the list. */
defineProps<{ item: ItemSummary }>()
const isAsking = ref(false)
</script>

<template>
    <button class="quiet" type="button" :aria-label="`Delete “${nameOf(item.video)}”`" @click="isAsking = true">
        <svg class="bin" aria-hidden="true" viewBox="0 0 16 16" width="18" height="18">
            <path d="M2.5 4h11M6 4V2.5h4V4M4 4l.7 9.5h6.6L12 4M6.7 6.5v4.5M9.3 6.5v4.5" />
        </svg>
    </button>
    <DeleteQuestion v-if="isAsking" :item="item" @close="isAsking = false" />
</template>

<style>
.bin {
    fill: none;
    stroke: currentColor;
    stroke-width: 1.3;
    stroke-linecap: round;
    stroke-linejoin: round;
}
</style>
