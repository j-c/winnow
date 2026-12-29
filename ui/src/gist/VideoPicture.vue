<script setup lang="ts">
import { computed } from 'vue'
import type { ItemDetail } from '../api/types'
import { inWords, lengthOf, partsOf } from '../player/marked'
import { player } from '../player/player'
import Timeline from './Timeline.vue'
import VideoLink from './VideoLink.vue'

/**
 * What stands in the video's place until it is played: its picture, and under it how to play it or only its marked points, unless YouTube has
 * just refused that. It has its shape before the picture is there.
 */
const props = defineProps<{ item: ItemDetail }>()
const video = computed(() => ({ itemId: props.item.id, videoId: props.item.video.videoId }))
const parts = computed(() => (props.item.gist ? partsOf(props.item.gist) : []))
const marked = computed(() => {
    const count = parts.value.length
    const length = lengthOf(parts.value, props.item.video.durationSeconds)
    return (count === 1 ? 'marked point' : `${count} marked points`) + (length === null ? '' : ` · ${inWords(length)}`)
})
</script>

<template>
    <div class="video-box video-picture">
        <div class="video-screen">
            <img :src="item.video.thumbnailUrl ?? undefined" alt="" width="480" height="270" />
        </div>
        <Timeline :item="item" />
        <div class="video-rows">
            <div class="rows">
                <div class="video-row">
                    <template v-if="!player.isRefused(item.id)">
                        <button class="play-video" type="button" @click="player.play(video, 0, { takesFocus: true })">
                            <svg aria-hidden="true" viewBox="0 0 12 12" width="12" height="12">
                                <path d="M3 1.5v9L10.5 6z" />
                            </svg>
                            Play video
                        </button>
                        <button
                            v-if="parts.length > 0"
                            type="button"
                            @click="player.playMarked(video, { takesFocus: true })"
                        >
                            <svg aria-hidden="true" viewBox="0 0 12 12" width="12" height="12">
                                <path d="M1 1.5v9L5.5 6zM6.5 1.5v9L11 6z" />
                            </svg>
                            <span><span class="more much">Play the </span>{{ marked }}</span>
                        </button>
                    </template>
                    <VideoLink v-if="parts.length === 0" :item="item" />
                </div>
                <div v-if="parts.length > 0" class="video-row">
                    <VideoLink :item="item" />
                </div>
            </div>
        </div>
    </div>
</template>

<style>
/*
 * The picture and the player have the same shape and the same rows under them, so nothing moves when one takes the place of the other
 * (specs/006-video-player/research.md, R4): one, or two in a narrow column when there are marked points. YouTube wants its player to be at least
 * 200 × 200 px.
 */
:root {
    --video-row: 3.25rem;
    --video-strip: 1.5rem;
    --video-under: calc(var(--video-strip) + var(--video-row)); /* all that is under an open player of a phone */
    /* Leaves a third of the window for the text. */
    --video-most: calc(100dvh * 2 / 3 - var(--bar) - var(--video-under));
}
:root[data-player='beside'] {
    /* The text has a half of its own there. */
    --video-most: calc(100dvh - var(--bar) - var(--video-under));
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
/* What plays stands first, and what leaves or closes the player at the other end, below it or beside it. */
.video-row:has(+ .video-row) {
    justify-content: flex-start;
}
.video-picture button svg,
.play-row svg {
    flex: none;
    fill: currentColor;
}
/* The picture plays it too. */
.play-video::after {
    position: absolute;
    inset: 0 0 auto;
    aspect-ratio: 16 / 9;
    min-height: 200px;
    content: '';
}
/* Where there is little room, some words are left out for the eye (007, ui.md "Words"). */
.video-rows {
    container-type: inline-size;
}
@container (max-width: 379px) {
    .video-row .more,
    .video-link.short .words {
        position: absolute;
        width: 1px;
        height: 1px;
        overflow: hidden;
        clip-path: inset(50%);
    }
}
/* All of it stands in one row where a column has the room, closed and open alike (007, research.md, R4). */
@container (min-width: 470px) {
    html:not([data-layout='phone']) .rows {
        display: flex;
    }
    html:not([data-layout='phone']) .rows > .video-row:last-child {
        flex: 1;
        min-width: 0;
    }
    html:not([data-layout='phone']) .rows > .video-row:empty {
        display: none;
    }
    html:not([data-layout='phone']) .rows > .video-row:not(:empty) + .video-row {
        padding-left: 0;
    }
}
@container (min-width: 470px) and (max-width: 639.9px) {
    html:not([data-layout='phone']) .video-row:has(+ .video-row) .much,
    html:not([data-layout='phone']) .video-row:not(:empty) + .video-row .much {
        position: absolute;
        width: 1px;
        height: 1px;
        overflow: hidden;
        clip-path: inset(50%);
    }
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
.gist .play-video::after {
    min-height: 0;
}
.gist > .video-box .video-row {
    flex-wrap: wrap;
    justify-content: flex-start;
    height: auto;
    min-height: var(--video-row);
    padding: 0.25rem 0;
}
</style>
