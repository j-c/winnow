<script setup lang="ts">
import type { ItemSummary } from '../api/types'
import { player } from '../player/player'
import VideoLink from './VideoLink.vue'

/**
 * What stands in the video's place until it is played: its picture, and under it how to play it, unless YouTube has just refused that. It has
 * its shape before the picture is there.
 */
const props = defineProps<{ item: ItemSummary }>()
const play = () => player.play({ itemId: props.item.id, videoId: props.item.video.videoId }, 0, { takesFocus: true })
</script>

<template>
    <div class="video-box video-picture">
        <div class="video-screen">
            <img :src="item.video.thumbnailUrl ?? undefined" alt="" width="480" height="270" />
        </div>
        <div class="video-row">
            <button v-if="!player.isRefused(item.id)" class="play-video" type="button" @click="play">
                <svg aria-hidden="true" viewBox="0 0 12 12" width="12" height="12"><path d="M3 1.5v9L10.5 6z" /></svg>
                Play video
            </button>
            <VideoLink :item="item" />
        </div>
    </div>
</template>

<style>
/*
 * The picture and the player have the same shape and the same row under them, so nothing moves when one takes the place of the other
 * (specs/006-video-player/research.md, R4). YouTube wants its player to be at least 200 × 200 px.
 */
:root {
    --video-row: 3.25rem;
    --video-most: calc(100dvh * 2 / 3 - var(--bar) - var(--video-row)); /* leaves a third of the window for the text */
}
:root[data-player='beside'] {
    --video-most: calc(100dvh - var(--bar) - var(--video-row)); /* which has a half of its own there */
}
.video-box {
    position: relative;
    width: min(100%, var(--video-most) * 16 / 9);
    min-width: min(100%, 200px);
    margin: 0 auto;
}
.video-screen {
    aspect-ratio: 16 / 9;
    width: 100%;
    min-height: 200px;
    background: var(--wn-line);
}
.video-screen img {
    display: block;
    width: 100%;
    height: 100%;
    object-fit: cover;
}
.video-row {
    display: flex;
    align-items: center;
    justify-content: flex-end;
    gap: 0.5rem;
    height: var(--video-row);
    padding: 0 0.5rem;
    font-size: 0.875rem;
    white-space: nowrap;
}
.video-row > .button,
.video-row > button {
    padding-inline: 0.625rem;
}
.play-video svg {
    flex: none;
    fill: currentColor;
}
/* The picture plays it too. */
.play-video::after {
    position: absolute;
    inset: 0 0 var(--video-row);
    content: '';
}

/* In the text of a phone it is part of the page: not larger than YouTube's picture is, and the row begins where the text does. */
.gist > .video-box {
    width: min(100%, 480px, (100dvh - var(--bar)) * 0.6 * 16 / 9);
    margin: 0;
}
.gist > .video-box .video-screen {
    min-height: 0;
    overflow: hidden;
    border-radius: var(--radius);
}
.gist > .video-box .video-row {
    flex-wrap: wrap;
    justify-content: flex-start;
    height: auto;
    min-height: var(--video-row);
    padding: 0.25rem 0;
}
</style>
