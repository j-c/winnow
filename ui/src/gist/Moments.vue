<script setup lang="ts">
import { useId } from 'vue'
import type { Addition, KeyPoint } from '../api/types'
import { clock } from '../text/format'
import VideoLink from './VideoLink.vue'

/** Moments of the video with what is said there: the key points, and in the same shape what watching adds (FR-018). */
withDefaults(
    defineProps<{ title: string; level?: 2 | 3; entries: (KeyPoint | Addition)[]; itemId: string; nothing?: string }>(),
    { level: 2, nothing: undefined },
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
            <li v-for="(entry, n) in entries" :key="n" class="moment" :class="{ filler: isFiller(entry) }">
                <VideoLink
                    class="button time"
                    :item-id="itemId"
                    :href="entry.videoUrl"
                    :aria-label="`Open the video at ${clock(entry.startSeconds)}`"
                >
                    <svg aria-hidden="true" viewBox="0 0 12 12" width="10" height="10">
                        <path d="M3 1.5v9L10.5 6z" />
                    </svg>
                    {{ clock(entry.startSeconds) }}
                </VideoLink>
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
    display: grid;
    grid-template-columns: 5.5rem minmax(0, 1fr);
    gap: 0.75rem;
    padding: 0.625rem 0;
    border-top: 1px solid var(--wn-line);
}
.time {
    justify-self: start;
    align-self: start;
    width: 100%;
    padding-inline: 0.375rem;
    font-size: 0.875rem;
    font-variant-numeric: tabular-nums;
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
