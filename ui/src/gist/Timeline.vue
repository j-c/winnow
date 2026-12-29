<script setup lang="ts">
import { computed } from 'vue'
import type { ItemDetail } from '../api/types'
import { partsOf, startNear } from '../player/marked'
import { player } from '../player/player'
import { currentOf } from './following'
import { toRead } from './moment'
import { useVideoOpened } from './opened'

/**
 * The strip under the video: where in it the key points are, and how much of it the marked parts are. Whoever cannot see it or has no pointer
 * finds all of it in the list, so it is not there for a screen reader or for Tab (specs/007-marked-points/contracts/ui.md, "The strip").
 */
const props = defineProps<{ item: ItemDetail }>()
const { click: opened } = useVideoOpened(() => props.item.id)
const entries = computed(() => (props.item.gist ? toRead(props.item.gist) : []))
const parts = computed(() => (props.item.gist ? partsOf(props.item.gist) : []))
const length = computed(() => props.item.video.durationSeconds ?? 0)
const current = computed(() =>
    player.isOpen(props.item.id) ? entries.value[currentOf(entries.value, player)]?.startSeconds : undefined,
)

const share = (seconds: number) => `${Math.min(1, seconds / length.value) * 100}%`

/** The same as a press on a time in the list, also when YouTube does not play the video here. */
function press(event: MouseEvent) {
    const { left, width } = (event.currentTarget as Element).querySelector('.timeline-line')!.getBoundingClientRect()
    const start = startNear(parts.value, entries.value, ((event.clientX - left) / width) * length.value)
    const { id, video } = props.item
    if (!player.isRefused(id)) return player.play({ itemId: id, videoId: video.videoId }, start)
    window.open(entries.value.find(({ startSeconds }) => startSeconds === start)!.videoUrl, '_blank', 'noopener')
    opened()
}
</script>

<template>
    <div class="timeline" aria-hidden="true">
        <div v-if="length > 0 && entries.length > 0" class="timeline-press" @click="press">
            <div class="timeline-line">
                <i
                    v-for="{ start, end } in parts"
                    :key="start"
                    class="timeline-part"
                    :class="{ now: start === current }"
                    :style="{ left: share(start), width: share((end ?? length) - start) }"
                ></i>
                <template v-for="(entry, n) in entries" :key="n">
                    <i
                        v-if="!entry.worthJumpingTo"
                        class="timeline-entry"
                        :class="{ now: entry.startSeconds === current }"
                        :style="{ left: share(entry.startSeconds) }"
                    ></i>
                </template>
            </div>
        </div>
    </div>
</template>

<style>
.timeline {
    height: 1.5rem; /* the number of --video-strip, which is 0 where the player has none, while the picture still has one */
}
[data-layout='phone'] .timeline:empty {
    display: none; /* in a column its room stays, so that nothing moves when the gist comes */
}
.timeline-press {
    display: grid;
    align-items: center;
    height: 100%;
    padding: 0 0.5rem;
    cursor: pointer;
}
.timeline-line {
    position: relative;
    height: 1rem;
}
.timeline-line::before {
    position: absolute;
    inset: calc(50% - 1px) 0 auto;
    border-top: 2px solid var(--wn-field-line);
    content: '';
}
.timeline-line i {
    position: absolute;
}
.timeline-entry {
    inset-block: 0.25rem;
    width: 3px;
    margin-left: -1px;
    border-radius: 1px;
    background: var(--wn-text-muted);
}
/* Two that touch are still two. */
.timeline-part {
    inset-block: 0.125rem;
    min-width: 5px;
    border-radius: 3px;
    border-right: 1px solid var(--wn-bg);
    background: var(--wn-mark);
}
.timeline-line .now {
    z-index: 1;
    inset-block: 0;
    outline: 2px solid var(--wn-now-ring);
    background: var(--wn-now-fill);
}
.timeline-entry.now {
    width: 6px;
    margin-left: -3px;
}
@media (forced-colors: active) {
    .timeline-line i {
        forced-color-adjust: none;
        border-color: Canvas;
        background: CanvasText;
    }
    .timeline-line .now {
        outline-color: CanvasText;
        background: Highlight;
    }
}
</style>
