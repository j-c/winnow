<script setup lang="ts">
import type { ItemSummary } from '../api/types'
import VideoLink from './VideoLink.vue'

/** The video's place: its picture and the way to YouTube (FR-013). It has its shape before the picture is there. */
defineProps<{ item: ItemSummary }>()
</script>

<template>
    <VideoLink class="picture" :item-id="item.id" :href="item.video.url">
        <img :src="item.video.thumbnailUrl ?? undefined" alt="" width="480" height="270" />
        <span class="button">
            <svg aria-hidden="true" viewBox="0 0 12 12" width="12" height="12"><path d="M3 1.5v9L10.5 6z" /></svg>
            Watch on YouTube
        </span>
    </VideoLink>
</template>

<style>
.picture {
    position: relative;
    display: grid;
    place-items: center;
    aspect-ratio: 16 / 9;
    /* Not higher than a part of the window, so that the text can be seen beside it, and never larger than the picture is. */
    width: min(100%, 480px, calc((100dvh - var(--bar)) * 0.6 * 16 / 9));
    overflow: hidden;
    border-radius: var(--radius);
    background: var(--wn-line);
}
.picture img {
    position: absolute;
    inset: 0;
    width: 100%;
    height: 100%;
    object-fit: cover;
}
.picture .button {
    position: absolute;
    bottom: 0.625rem;
    left: 0.625rem;
}
.picture svg,
.time svg {
    flex: none;
    fill: currentColor;
}
</style>
