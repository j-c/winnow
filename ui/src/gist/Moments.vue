<script setup lang="ts">
import { useId } from 'vue'
import type { Addition, ItemSummary, KeyPoint } from '../api/types'
import { clock } from '../text/format'
import TimeLink from './TimeLink.vue'

/**
 * Moments of the video with what is said there: the key points, and in the same shape what watching adds (FR-018). The one that the video is
 * at says so in words, because neither a colour nor a bar can be read out (006 FR-018).
 */
withDefaults(
    defineProps<{
        title: string
        level?: 2 | 3
        entries: (KeyPoint | Addition)[]
        item: ItemSummary
        nothing?: string
        /** The number of the one that the video is at; -1 for none. */
        current?: number
        isPaused?: boolean
    }>(),
    { level: 2, nothing: undefined, current: -1 },
)
const emit = defineEmits<{ transcript: [seconds: number] }>()
const heading = useId()

const isKeyPoint = (entry: KeyPoint | Addition): entry is KeyPoint => 'text' in entry
const isFiller = (entry: KeyPoint | Addition) => !isKeyPoint(entry) && entry.kind === 'filler'
</script>

<template>
    <section class="moments" :aria-labelledby="heading">
        <component :is="`h${level}`" :id="heading">{{ title }}</component>
        <p v-if="entries.length === 0">{{ nothing }}</p>
        <ol v-else>
            <li
                v-for="(entry, n) in entries"
                :key="n"
                class="moment"
                :class="{ filler: isFiller(entry) }"
                :aria-current="n === current ? 'true' : undefined"
            >
                <div class="moment-time">
                    <TimeLink :item="item" :seconds="entry.startSeconds" :href="entry.videoUrl" />
                    <p v-if="n === current" class="now-words">{{ isPaused ? 'Paused' : 'Now playing' }}</p>
                </div>
                <div class="moment-content">
                    <p class="moment-text">{{ isKeyPoint(entry) ? entry.text : entry.what }}</p>
                    <q v-if="isKeyPoint(entry) && entry.quote" class="muted">{{ entry.quote }}</q>
                    <p v-if="isFiller(entry)" class="small">filler</p>
                    <p v-if="entry.worthJumpingTo" class="worth small">worth jumping to</p>
                    <a
                        v-if="isKeyPoint(entry)"
                        class="to-transcript small muted"
                        :href="`#t${entry.startSeconds}`"
                        @click.prevent="emit('transcript', entry.startSeconds)"
                        >In transcript<span class="visually-hidden"> at {{ clock(entry.startSeconds) }}</span></a
                    >
                </div>
            </li>
        </ol>
    </section>
</template>

<style>
.moments {
    display: grid;
    gap: 0.5rem;
}
.moment {
    position: relative;
    display: grid;
    grid-template-columns: 5.5rem minmax(0, 1fr);
    gap: 0.75rem;
    margin-inline: -0.75rem; /* room for the colour behind the current one, so that no text moves for it */
    padding: 0.625rem 0.75rem;
}
.moment::before {
    position: absolute;
    inset: 0 0.75rem auto;
    border-top: 1px solid var(--wn-line);
    content: '';
}
.moment-time {
    min-height: calc(var(--target) + 1.125rem); /* as high as with the words under the time */
}
.moment[aria-current] {
    background: var(--wn-now-bg);
}
.moment[aria-current]::after {
    position: absolute;
    inset: 0 auto 0 0;
    border-left: 4px solid var(--wn-now-ring);
    content: '';
}
.moment[aria-current] .time {
    border-color: var(--wn-now-ring);
    background: var(--wn-now-fill);
    color: var(--wn-on-now-fill);
}
.now-words {
    padding-top: 0.25rem;
    color: var(--wn-now-text);
    font-size: 0.75rem;
    font-weight: 700;
    line-height: 0.875rem;
    text-align: center;
    white-space: nowrap;
}
.moment-content {
    display: grid;
    gap: 0.25rem;
    justify-items: start;
    padding-top: 0.5rem;
}
.moment q {
    font-style: italic;
}
.filler .moment-content {
    color: var(--wn-text-muted);
}
.worth {
    color: var(--wn-mark);
    font-weight: 600;
}
.to-transcript {
    display: inline-flex;
    align-items: center;
    min-width: var(--target);
    min-height: var(--target);
}
</style>
