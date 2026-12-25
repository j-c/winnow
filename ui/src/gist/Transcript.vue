<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, onUnmounted, ref, toRef, useTemplateRef, watch } from 'vue'
import { useRoute } from 'vue-router'
import { useTranscript } from '../api/queries'
import type { ItemSummary } from '../api/types'
import { layout } from '../layout/layout'
import { usePlace } from '../layout/place'
import Failed from '../parts/Failed.vue'
import Loading from '../parts/Loading.vue'
import { clock } from '../text/format'
import { momentOf, takesFocus, wantedMoment } from './moment'
import { useVideoOpened } from './opened'

/**
 * All captions with their times. A long transcript must not hold up the gist, so its lines are drawn in portions, one in each frame
 * (research R11).
 */
const props = defineProps<{ item: ItemSummary }>()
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
const opened = useVideoOpened(() => props.item.id)
const onLink = (act: (event: MouseEvent) => void) => (event: MouseEvent) => {
    if ((event.target as Element).closest('a')) act(event)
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
const current = computed(() => {
    const moment = momentOf(route.hash)
    return moment === null ? -1 : lineAt(moment)
})

const list = useTemplateRef('list')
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
        @click="onLink(opened.click)($event)"
        @auxclick="onLink(opened.auxclick)($event)"
    >
        <li
            v-for="(line, n) in lines.slice(0, shown)"
            :id="line.id"
            :key="n"
            v-memo="[line, n === current]"
            :aria-current="n === current ? 'true' : undefined"
            tabindex="-1"
        >
            <a :href="`${item.video.url}&t=${line.second}s`" target="_blank" rel="noopener noreferrer">{{
                line.time
            }}</a>
            <span>{{ line.text }}</span>
        </li>
    </ol>
</template>

<style>
.transcript li {
    display: grid;
    grid-template-columns: 4.5rem minmax(0, 1fr);
    align-items: baseline;
    content-visibility: auto;
    contain-intrinsic-height: auto 2.75rem; /* not the width, which would hold the column open after it got narrower */
}
.transcript li[aria-current] {
    background: var(--wn-now-bg);
    box-shadow: -4px 0 var(--wn-now-ring); /* a bar beside it, for whoever cannot tell the colours apart */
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
