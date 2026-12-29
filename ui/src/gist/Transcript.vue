<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, onUnmounted, ref, toRef, useTemplateRef, watch } from 'vue'
import { useRoute } from 'vue-router'
import { useTranscript } from '../api/queries'
import type { ItemSummary } from '../api/types'
import { layout } from '../layout/layout'
import { usePlace } from '../layout/place'
import Failed from '../parts/Failed.vue'
import Loading from '../parts/Loading.vue'
import { player } from '../player/player'
import { clock } from '../text/format'
import type { Reading } from './follow'
import { currentOf } from './following'
import { momentOf, takesFocus, wantedMoment } from './moment'
import { useTimes } from './opened'

/**
 * All captions with their times. A long transcript must not hold up the gist, so its lines are drawn in portions, one in each frame
 * (research R11).
 */
const props = defineProps<{ item: ItemSummary }>()
/** It has gone to a line that was asked for. */
const emit = defineEmits<{ went: [] }>()
const route = useRoute()
const place = usePlace()
const portion = 400

const {
    data: transcript,
    error,
    refetch,
} = useTranscript(
    toRef(() => props.item.id),
    ref(true),
)
const times = useTimes(() => props.item)
/** One for all lines, of which there can be thousands. */
function onTime(event: MouseEvent, act: (event: MouseEvent, seconds: number) => void) {
    const line = (event.target as Element).closest('a')?.closest('li')
    if (line) act(event, lines.value[[...list.value!.children].indexOf(line)]!.second)
}

const lines = computed(() => {
    let last = -1
    return (transcript.value?.segments ?? []).map((segment) => {
        const second = Math.floor(segment.startSeconds)
        // The first line of a second has the anchor that key points and old links lead to.
        const id = second === last ? undefined : `t${second}`
        last = second
        return { id, second, time: clock(second), text: segment.text }
    })
})

const shown = ref(0)
let frame = 0
function drawMore() {
    if (shown.value >= lines.value.length) return
    shown.value += portion
    frame = requestAnimationFrame(drawMore)
}
onMounted(() => watch(lines, drawMore, { immediate: true }))
onUnmounted(() => cancelAnimationFrame(frame))

/** The line of that second, or else the one that was being spoken. */
function lineAt(moment: number): number {
    const exact = lines.value.findIndex((line) => line.id === `t${moment}`)
    return exact >= 0 ? exact : lines.value.findLastIndex((line) => line.second <= moment)
}
/** The one that an address or a key point led to. */
const asked = computed(() => {
    const moment = momentOf(route.hash)
    return moment === null ? -1 : lineAt(moment)
})
/** The one that is being spoken in the open video. */
const spoken = computed(() => (player.isOpen(props.item.id) ? currentOf(transcript.value?.segments ?? [], player) : -1))

const list = useTemplateRef('list')
/** So many lines after the one that is spoken can be read as well. */
const ahead = 3
/** As long as nothing is spoken yet, the line of the moment that the video is sent to. */
async function showSpoken() {
    const n = spoken.value >= 0 ? spoken.value : lineAt(player.second(props.item.id))
    const last = Math.min(n + ahead, lines.value.length - 1)
    if (n < 0) return
    shown.value = Math.max(shown.value, last + 1)
    await nextTick()
    const drawn = list.value?.children
    if (drawn?.[last]) await place.showAhead(drawn[n]!, drawn[last])
}
const reading: Reading = {
    current: () => (spoken.value < 0 ? undefined : spoken.value),
    block: () => list.value?.children[spoken.value] ?? null,
    show: showSpoken,
    goTo: showSpoken,
    seconds: () => lines.value[spoken.value]!.second,
}
defineExpose({ reading })
watch(
    [wantedMoment, lines],
    async ([moment]) => {
        if (moment === null || lines.value.length === 0) return
        wantedMoment.value = null
        const n = lineAt(moment)
        if (n < 0) return
        shown.value = Math.max(shown.value, n + 1)
        await nextTick()
        const line = list.value?.children[n]
        if (takesFocus.value) (line as HTMLElement | undefined)?.focus({ preventScroll: true })
        takesFocus.value = true
        if (line) await place.goTo(line)
        emit('went')
    },
    { immediate: true, flush: 'post' },
)

// When a window gets wider, the transcript moves out of the gist into its own column, and the line that was being read with it.
onBeforeUnmount(() => {
    if (route.params['id'] !== props.item.id) return // another gist was chosen, and that one starts at its top
    const line = place.current()
    const n = layout.value !== 'phone' && line ? [...(list.value?.children ?? [])].indexOf(line) : -1
    if (n < 0) return
    takesFocus.value = false
    wantedMoment.value = lines.value[n]!.second
})
</script>

<template>
    <Failed
        v-if="!transcript && error"
        what="The transcript could not be loaded."
        :problem="error"
        @again="refetch()"
    />
    <Loading v-else-if="!transcript" />
    <ol
        v-else
        ref="list"
        class="transcript"
        @click="onTime($event, times.click)"
        @auxclick="onTime($event, times.auxclick)"
    >
        <li
            v-for="(line, n) in lines.slice(0, shown)"
            :id="line.id"
            :key="n"
            v-memo="[line, n === asked, n === spoken, times.isRefused()]"
            :aria-current="n === spoken ? 'true' : n === asked ? 'location' : undefined"
            :class="{ asked: n === asked }"
            tabindex="-1"
        >
            <a
                :href="`${item.video.url}&t=${line.second}s`"
                target="_blank"
                rel="noopener noreferrer"
                :aria-label="times.name(line.second)"
                ><b v-if="n === spoken">{{ line.time }}</b
                ><template v-else>{{ line.time }}</template></a
            >
            <span>{{ line.text }}</span>
        </li>
    </ol>
</template>

<style>
.transcript li {
    position: relative;
    display: grid;
    margin-left: -0.5rem;
    padding-left: 0.5rem;
    grid-template-columns: 4.5rem minmax(0, 1fr);
    align-items: baseline;
    content-visibility: auto;
    contain-intrinsic-height: auto 2.75rem; /* not the width, which would hold the column open after it got narrower */
}
/* What is being spoken: its time looks like that of the current key point. */
.transcript li[aria-current='true'] {
    background: var(--wn-now-bg);
}
.transcript a b {
    margin-inline: calc(-0.375rem - 1px); /* the figures stay where they are */
    padding: 0.125rem 0.375rem;
    border: 1px solid var(--wn-now-ring);
    border-radius: 0.375rem;
    background: var(--wn-now-fill);
    color: var(--wn-on-now-fill);
}
/* Where a key point led to: a bar beside the line. The colours for "now" would say that it is playing. */
.transcript li.asked::before {
    position: absolute;
    inset: 0 auto 0 0;
    border-left: 4px solid var(--wn-text);
    content: '';
}
.transcript li:focus {
    outline: none;
}
.transcript a {
    display: inline-flex;
    align-items: center;
    min-width: var(--target);
    min-height: var(--target);
    color: var(--wn-text-muted);
    font-size: 0.875rem;
    font-variant-numeric: tabular-nums;
}
</style>
