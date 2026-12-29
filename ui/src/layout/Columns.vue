<script setup lang="ts">
import { computed, onBeforeUnmount, watch } from 'vue'
import { useRoute } from 'vue-router'
import GistPage from '../gist/GistPage.vue'
import TranscriptColumn from '../gist/TranscriptColumn.vue'
import ListColumn from '../library/ListColumn.vue'
import StartPlace from '../library/StartPlace.vue'
import { player } from '../player/player'
import Player from '../player/Player.vue'
import { useTitle } from '../title'
import { layout } from './layout'

/**
 * The library and the open gist side by side, or one of them on a phone. The order in the document is the order for Tab and for screen
 * readers: list, gist, the video's place, transcript (contracts/ui.md). Only styles move the parts, so nothing in them is lost when the
 * layout changes. The video's place is there without a gist as well, and then hidden: a player that leaves the document loads anew.
 */
const route = useRoute()
const id = computed(() => (route.name === 'gist' ? String(route.params['id']) : undefined))
const listIsThePage = computed(() => layout.value === 'phone' && id.value === undefined)
useTitle(() => (route.name === 'library' ? null : undefined))

const isPlayed = computed(() => player.isOpen(id.value))
const hasVideo = computed(() => id.value !== undefined && (layout.value !== 'phone' || isPlayed.value))
// The video ends with its gist. At once, because a frame loses what is in it as soon as these columns leave the document.
watch(id, () => player.leave(), { flush: 'sync' })
watch(
    () => route.name,
    (name) => name !== 'library' && name !== 'gist' && player.remove(),
    { flush: 'sync' },
)
onBeforeUnmount(() => player.remove())
</script>

<template>
    <div class="columns" :class="{ open: id !== undefined, playing: isPlayed }">
        <!-- A role and not another element: that would draw the list anew when the layout changes. -->
        <div
            :id="listIsThePage ? 'content' : undefined"
            class="list-column"
            data-scrolls
            :role="listIsThePage ? 'main' : 'navigation'"
            aria-label="Library"
            :tabindex="listIsThePage ? -1 : undefined"
        >
            <ListColumn :open-id="id" />
        </div>
        <main v-if="!listIsThePage" id="content" class="gist-column" data-scrolls tabindex="-1">
            <GistPage v-if="id !== undefined" :id="id" :key="id" />
            <StartPlace v-else />
        </main>
        <section v-show="hasVideo" class="video-column" aria-label="Video"><Player :id="id" /></section>
        <section
            v-if="id !== undefined && layout !== 'phone'"
            class="transcript-column"
            data-scrolls
            aria-label="Transcript"
        >
            <TranscriptColumn :id="id" :key="id" />
        </section>
    </div>
</template>

<style>
.columns {
    display: grid;
}

/* On a phone one of the two is the page, and the page itself scrolls. */
[data-layout='phone'] .columns {
    display: flex; /* in a grid the player could not stay in sight beyond its own row */
    flex-direction: column;
}
[data-layout='phone'] .columns > * {
    min-width: 0;
}
[data-layout='phone'] .columns.open .list-column {
    display: none;
}
[data-layout='phone'] .video-column {
    order: -1;
    border-bottom: 1px solid var(--wn-line);
    background: var(--wn-bg);
}
/*
 * Docked: the text scrolls below it. What gets the focus in the text is brought into sight there, and not behind the player. A margin of the
 * whole page would do that too, but then browsers would also scroll for the player's own buttons, which are in sight already.
 */
[data-player='docked'] .video-column {
    position: sticky;
    top: var(--bar);
    z-index: 5;
}
[data-player='docked'] .columns.playing .gist-column :is(a, button, input, [tabindex]) {
    scroll-margin-top: calc(var(--bar) + max(200px, min(100vw * 9 / 16, var(--video-most))) + var(--video-under) + 1px);
}
/*
 * With marked points the picture in the text has a row more than the player here. That much room stays at the top of the page, or what one
 * reads there would jump up when a video opens, and down again afterwards.
 */
[data-player='docked'] .columns.playing .video-column:has(.has-marked) {
    margin-bottom: var(--video-row);
}
/* On its side: the text scrolls in the left half, and the player stays in the right one. */
[data-player='beside'] .columns.playing {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
}
[data-player='beside'] .columns.playing > :is(.gist-column, .video-column) {
    grid-row: 1;
}
[data-player='beside'] .video-column {
    position: sticky;
    top: var(--bar);
    grid-column: 2;
    align-self: start;
    border-bottom: 0;
}
/* Low and narrow, there is no rule: it stands above the text and scrolls with it. */

/* Everywhere else each column scrolls by itself, and the page does not: the columns fill what the bar and a notice leave of the window. */
html:not([data-layout='phone']) #app:has(> .columns) {
    display: flex;
    flex-direction: column;
    height: 100dvh;
}
html:not([data-layout='phone']) .columns {
    flex: 1;
    grid-template-rows: auto minmax(0, 1fr);
    min-height: 0;
}
html:not([data-layout='phone']) .columns > * {
    position: relative; /* also what is only for screen readers scrolls with its column */
    min-width: 0;
    overflow-y: auto;
    border-left: 1px solid var(--wn-line);
}
html:not([data-layout='phone']) .columns > .list-column {
    border-left: 0;
}
html:not([data-layout='phone']) :is(.list-column, .gist-column) {
    grid-row: 1 / 3;
}
html:not([data-layout='phone']) .video-column {
    grid-row: 1;
    border-bottom: 1px solid var(--wn-line);
}
html:not([data-layout='phone']) .transcript-column {
    grid-row: 2;
}

[data-layout='tablet'] .columns {
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
}
[data-layout='tablet'] .columns.open {
    grid-template-columns: 72px minmax(0, 1fr) minmax(0, 1fr);
}
[data-layout='desktop'] .columns {
    grid-template-columns: 320px minmax(0, 1fr);
}
[data-layout='desktop'] .columns.open {
    grid-template-columns: 320px minmax(0, 1fr) minmax(0, 1fr);
}
:is([data-layout='tablet'], [data-layout='desktop']) :is(.video-column, .transcript-column) {
    grid-column: 3;
}
[data-layout='wide'] .columns {
    grid-template-columns: 360px minmax(0, 1fr);
}
[data-layout='wide'] .columns.open {
    grid-template-columns: 360px minmax(0, 760px) minmax(0, 1fr) minmax(0, 1fr);
}
[data-layout='wide'] .video-column {
    grid-column: 3;
}
[data-layout='wide'] .columns > .transcript-column {
    grid-row: 1 / 3;
    grid-column: 4;
}
</style>
