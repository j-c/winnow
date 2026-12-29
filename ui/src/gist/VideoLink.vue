<script setup lang="ts">
import { computed } from 'vue'
import type { ItemSummary } from '../api/types'
import { player } from '../player/player'
import { useVideoOpened } from './opened'

/**
 * Opens the video beside Winnow, or in the YouTube app of a phone, at the second that plays in Winnow. An ordinary link, which also marks the
 * video as watched.
 */
const props = defineProps<{
    item: ItemSummary
    /** Says less, and with very little room it is only a sign. Nothing is left out for a screen reader. */
    isShort?: boolean
}>()
const opened = useVideoOpened(() => props.item.id)
const second = computed(() => player.second(props.item.id))
</script>

<template>
    <a
        class="button video-link"
        :class="{ short: isShort }"
        :href="second === 0 ? item.video.url : `${item.video.url}&t=${second}s`"
        target="_blank"
        rel="noopener noreferrer"
        v-on="opened"
        ><svg v-if="isShort" aria-hidden="true" viewBox="0 0 12 12" width="14" height="14">
            <path d="M5 2H2v8h8V7M7 2h3v3M10 2L5.5 6.5" /></svg
        ><span class="words"><span :class="isShort ? 'visually-hidden' : 'much'">Watch on </span>YouTube</span></a
    >
</template>

<style>
.video-link svg {
    display: none;
    flex: none;
    fill: none;
    stroke: currentColor;
    stroke-width: 1.5;
}
@container (max-width: 379px) {
    .video-link svg {
        display: block;
    }
}
</style>
