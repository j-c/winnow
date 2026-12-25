<script setup lang="ts">
import { computed, toRef } from 'vue'
import { library, useItem } from '../api/queries'
import VideoPicture from './VideoPicture.vue'

/** Where a later spec puts the player. It has its height from the start, so that the transcript below never moves (FR-013). */
const props = defineProps<{ id: string }>()
const { data: item, isError } = useItem(toRef(props, 'id'))
const isThere = computed(() => !library.isMissed(props.id) && (item.value !== undefined || !isError.value))
</script>

<template>
    <div v-if="isThere" class="video-place">
        <VideoPicture v-if="item" :item="item" />
    </div>
</template>

<style>
.video-place {
    display: grid;
    place-items: center;
    aspect-ratio: 16 / 9;
    width: min(100%, calc((100dvh - var(--bar)) * 0.6 * 16 / 9));
    margin: 0 auto;
}
</style>
