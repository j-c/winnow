<script setup lang="ts">
import { computed, nextTick, useTemplateRef, watch } from 'vue'
import { layout } from '../layout/layout'
import { player } from './player'

/**
 * What plays: the whole video or only its marked points, with a way to the next one and back. It says so while the video moves by itself, and
 * one press ends that (specs/007-marked-points/contracts/ui.md, "Controls").
 */
defineProps<{ count: number }>()

/** What is left out on a phone, and in a narrow column, stays there for a screen reader. */
const more = computed(() => ['more', { 'visually-hidden': layout.value === 'phone' }])

// Neither sign takes the focus along when it goes away.
const row = useTemplateRef('row')
watch(
    () => player.part === null,
    async (isWhole) => {
        const hadFocus = row.value?.querySelector('.step:focus')
        if (!isWhole || !hadFocus) return
        await nextTick()
        row.value?.querySelector<HTMLElement>('[aria-pressed=true]')?.focus({ preventScroll: true })
    },
    { flush: 'sync' }, // while they are still there
)
</script>

<template>
    <div ref="row" class="video-row play-row">
        <template v-if="player.part">
            <button class="step" type="button" aria-label="Previous marked point" @click="player.previous()">
                <svg aria-hidden="true" viewBox="0 0 12 12" width="14" height="14">
                    <path d="M2 2h1.5v8H2zM10 2v8L4.5 6z" />
                </svg>
            </button>
            <button
                class="step"
                type="button"
                aria-label="Next marked point"
                :aria-disabled="player.partNumber === count - 1"
                @click="player.next()"
            >
                <svg aria-hidden="true" viewBox="0 0 12 12" width="14" height="14">
                    <path d="M8.5 2H10v8H8.5zM2 2v8l5.5-4z" />
                </svg>
            </button>
        </template>
        <div class="what-plays" role="group" aria-label="What plays">
            <button type="button" :aria-pressed="player.part === null" @click="player.toWhole()">
                <span>Whole<span :class="more"> video</span></span>
            </button>
            <button type="button" :aria-pressed="player.part !== null" @click="player.toMarked()">
                <span v-if="player.part"
                    ><span :class="more" class="much">Marked point </span>{{ player.partNumber + 1 }} of
                    {{ count }}</span
                >
                <span v-else>Marked<span :class="more"> points</span></span>
            </button>
        </div>
    </div>
</template>

<style>
.play-row .step {
    padding: 0;
}
.play-row [aria-disabled='true'] {
    border-color: var(--wn-line);
    color: var(--wn-text-muted);
    cursor: default;
}
.what-plays {
    display: flex;
    min-width: 0;
}
.what-plays button {
    padding-inline: 0.625rem;
}
.what-plays button:first-child {
    border-start-end-radius: 0;
    border-end-end-radius: 0;
}
.what-plays button:last-child {
    margin-left: -1px;
    border-start-start-radius: 0;
    border-end-start-radius: 0;
}
</style>
