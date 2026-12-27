<script setup lang="ts">
import type { ItemSummary } from '../api/types'
import { clock } from '../text/format'
import { useTimes } from './opened'

/** The time of a key point or of a part of the video, which plays from there. */
const props = defineProps<{ item: ItemSummary; seconds: number; href: string }>()
const times = useTimes(() => props.item)
</script>

<template>
    <a
        class="button time"
        :href="href"
        target="_blank"
        rel="noopener noreferrer"
        :aria-label="times.name(seconds)"
        @click="times.click($event, seconds)"
        @auxclick="times.auxclick"
    >
        <svg aria-hidden="true" viewBox="0 0 12 12" width="10" height="10"><path d="M3 1.5v9L10.5 6z" /></svg>
        {{ clock(seconds) }}
    </a>
</template>

<style>
.time {
    justify-self: start;
    align-self: start;
    width: 100%;
    padding-inline: 0.375rem;
    font-size: 0.875rem;
    font-variant-numeric: tabular-nums;
}
.time svg {
    flex: none;
    fill: currentColor;
}
</style>
