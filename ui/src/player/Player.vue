<script setup lang="ts">
import { computed, onMounted, toRef, useTemplateRef, watch } from 'vue'
import { markWatched } from '../api/items'
import { library, live, useItem } from '../api/queries'
import Timeline from '../gist/Timeline.vue'
import VideoLink from '../gist/VideoLink.vue'
import VideoPicture from '../gist/VideoPicture.vue'
import { layout } from '../layout/layout'
import { partsOf } from './marked'
import { player, standsIn } from './player'
import PlayRow from './PlayRow.vue'

/**
 * The video's place: its picture, or the player when it is open. It has its height from the start, so that the transcript below never moves
 * (004 FR-013). It is there without a gist as well, because the player is kept in it.
 */
const props = defineProps<{ id: string | undefined }>()
const { data: item, isError } = useItem(toRef(props, 'id'))
const isMissed = computed(() => props.id !== undefined && library.isMissed(props.id))
const isThere = computed(() => !isMissed.value && (item.value !== undefined || !isError.value))
const isOpen = computed(() => player.isOpen(props.id))

const host = useTemplateRef('host')
onMounted(() => standsIn(host.value!))
player.watched = { after: () => live.watchedAfterSeconds.value, set: markWatched }
const parts = computed(() => (item.value?.gist ? partsOf(item.value.gist) : []))
player.parts = () => parts.value
watch(parts, () => player.partsChanged(), { flush: 'sync' }) // before anything is drawn with the old ones

/** Where all of it is one row, the hint needs the place. Nothing plays yet then. */
const hasSwitch = computed(
    () => isOpen.value && parts.value.length > 0 && player.problem === null && !player.needsPress,
)

// Its page only says that the gist was deleted, so there is nothing left that is played.
watch(isMissed, (missed) => missed && player.leave())

const words = {
    refused: 'YouTube does not play this video here.',
    failed: 'The video could not be played.',
    silent: 'The player could not be loaded.',
}

// The focus does not get lost with the player, or the button, that had it. Another part of the page keeps it.
const box = useTemplateRef('box')
const shown = computed(() => (isOpen.value ? (player.problem ?? 'player') : 'picture'))
let hadFocus: string | undefined
watch(shown, () => (hadFocus = box.value?.contains(document.activeElement) ? props.id : undefined), { flush: 'sync' }) // before it is gone
watch(
    shown,
    (now) => {
        if (now === 'player' || hadFocus === undefined || hadFocus !== props.id) return // what is pressed to play gives it to the player
        const place =
            now === 'picture' ? '.video-picture .video-row' : '.video-column .video-box:not(.video-picture) .video-row'
        document.querySelector<HTMLElement>(`${place} :is(a, button)`)?.focus({ preventScroll: true })
    },
    { flush: 'post' }, // when the other one is there
)
</script>

<template>
    <div v-show="isThere">
        <template v-if="!isOpen && layout !== 'phone'">
            <VideoPicture v-if="item" :item="item" />
            <div v-else class="video-box">
                <div class="video-screen"></div>
                <div class="timeline"></div>
                <div class="video-row"></div>
            </div>
        </template>
        <div v-show="isOpen" ref="box" class="video-box" :class="{ 'has-marked': parts.length > 0 }">
            <div class="video-screen">
                <div v-show="player.problem === null" ref="host" class="video-host"></div>
                <p v-if="isOpen && player.problem" class="video-problem" role="alert">{{ words[player.problem] }}</p>
            </div>
            <Timeline v-if="isOpen && item" :item="item" />
            <div class="video-rows">
                <div class="rows">
                    <PlayRow v-if="hasSwitch" :count="parts.length" />
                    <div v-else-if="parts.length > 0 && layout !== 'phone'" class="video-row"></div>
                    <div class="video-row">
                        <p class="video-hint" role="status">
                            {{ player.needsPress ? 'Press play in the player.' : '' }}
                        </p>
                        <button
                            v-if="player.problem === 'failed' || player.problem === 'silent'"
                            type="button"
                            @click="player.tryAgain()"
                        >
                            Try again
                        </button>
                        <VideoLink v-if="item" :item="item" :is-short="hasSwitch && layout === 'phone'" />
                        <button class="close-player" type="button" aria-label="Close player" @click="player.close()">
                            <svg aria-hidden="true" viewBox="0 0 12 12" width="14" height="14">
                                <path d="M2 2l8 8M10 2l-8 8" />
                            </svg>
                        </button>
                    </div>
                </div>
            </div>
        </div>
    </div>
</template>

<style>
.video-host {
    height: 100%;
    min-height: inherit; /* for Safari's engine, 100% is what 16:9 gives, also where the least height is more */
}
.video-screen iframe {
    display: block;
    width: 100%;
    height: 100%;
    border: 0;
}
.video-problem {
    display: grid;
    place-items: center;
    height: 100%;
    min-height: inherit;
    padding: 1rem;
    text-align: center;
}
/* On a phone, all of it stands in one row. */
[data-layout='phone'] .video-column .rows {
    display: flex;
}
[data-layout='phone'] .video-column .video-row {
    gap: 0.25rem;
}
[data-layout='phone'] .video-column .video-row:last-child {
    flex: 1;
    min-width: 0;
}
[data-layout='phone'] .play-row {
    min-width: 0;
    padding-right: 0;
}
[data-layout='phone'] .play-row + .video-row {
    padding-left: 0.25rem;
}
/* If there is too little room for both, the switch gives some of the margin around its words. */
[data-layout='phone'] .video-column .play-row + .video-row {
    min-width: min-content;
}
/* Low and narrow, as at 400% zoom, the row is as wide as the window, and the player above it is not. */
[data-player='above'] .video-column .video-box {
    width: 100%;
}
[data-player='above'] .video-column :is(.video-screen, .timeline) {
    width: min(100%, var(--video-most) * 16 / 9);
    min-width: min(100%, 200px);
    margin: 0 auto;
}
/* In low windows the strip would take the player's place, or the text's. */
@media (max-height: 499px) {
    [data-player='docked'] {
        --video-strip: 0rem;
    }
    [data-player='docked'] .video-column .timeline {
        display: none;
    }
}
@media (max-height: 332px) {
    [data-player='beside'] {
        --video-strip: 0rem;
    }
    [data-player='beside'] .video-column .timeline {
        display: none;
    }
}
@container (max-width: 339px) {
    [data-layout='phone'] .video-column .video-row {
        gap: 0.125rem;
        padding-inline: 0.25rem;
    }
    [data-layout='phone'] .play-row + .video-row {
        padding-left: 0.125rem;
    }
}
/* Beside the buttons there is room for two lines of it, also in the narrowest window. */
.video-hint {
    flex: 1;
    min-width: 0;
    line-height: 1.25;
    white-space: normal;
}
.close-player svg {
    flex: none;
    fill: none;
    stroke: currentColor;
    stroke-width: 1.5;
    stroke-linecap: round;
}
</style>
