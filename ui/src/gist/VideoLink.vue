<script setup lang="ts">
import { computed } from 'vue'
import type { ItemSummary } from '../api/types'
import { player } from '../player/player'
import { useVideoOpened } from './opened'

/**
 * Opens the video beside Winnow, or in the YouTube app of a phone, at the second that plays in Winnow. An ordinary link, which also marks the
 * video as watched.
 */
const props = defineProps<{ item: ItemSummary }>()
const opened = useVideoOpened(() => props.item.id)
const second = computed(() => player.second(props.item.id))
</script>

<template>
    <a
        class="button video-link"
        :href="second === 0 ? item.video.url : `${item.video.url}&t=${second}s`"
        target="_blank"
        rel="noopener noreferrer"
        v-on="opened"
        ><span><span class="more">Watch on </span>YouTube</span></a
    >
</template>
