<script setup lang="ts">
import { computed, nextTick, ref, toRef, useTemplateRef, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { Problem } from '../api/client'
import { library, useItem } from '../api/queries'
import { announce } from '../layout/announce'
import { layout, playerPlace } from '../layout/layout'
import { keepPlace } from '../layout/place'
import Failed from '../parts/Failed.vue'
import Fold from '../parts/Fold.vue'
import Loading from '../parts/Loading.vue'
import Failure from '../library/Failure.vue'
import { player } from '../player/player'
import { nameOf, statusWords, transcriptTitle } from '../text/format'
import { useTitle } from '../title'
import AboutGist from './AboutGist.vue'
import BackToNow from './BackToNow.vue'
import DeleteGist from './DeleteGist.vue'
import { currentOf } from './following'
import GistHead from './GistHead.vue'
import { momentOf, toRead, wantedMoment } from './moment'
import Moments from './Moments.vue'
import Notes from './Notes.vue'
import ReprocessGist from './ReprocessGist.vue'
import SuggestAgain from './SuggestAgain.vue'
import Suggestion from './Suggestion.vue'
import Transcript from './Transcript.vue'
import VideoPicture from './VideoPicture.vue'

/** One gist, or what became of it. Its parts stand in the order of contracts/ui.md. */
const props = defineProps<{ id: string }>()
const route = useRoute()
const router = useRouter()
const { data: item, error, isFetching, isPlaceholderData, refetch } = useItem(toRef(props, 'id'))
const gist = computed(() => item.value?.gist ?? null)

// What was deleted elsewhere stays readable until the owner wants something of it. Opening it is that already.
const isNotThere = () => error.value instanceof Problem && error.value.status === 404
if (library.isGone(props.id)) library.missed(props.id)
const opening = watch([isFetching, error], () => {
    if (isFetching.value || (!error.value && (isPlaceholderData.value || !item.value))) return
    if (isNotThere() && item.value) library.missed(props.id)
    opening.stop()
})
const isGone = computed(() => library.isMissed(props.id))

useTitle(() =>
    isGone.value ? 'Deleted' : item.value ? nameOf(item.value.video) : isNotThere() ? 'No such gist' : undefined,
)

watch(
    () => item.value?.status,
    (now, before) => {
        if (now && before) announce(statusWords(now))
    },
)
// One message for a new gist, which always has a new suggestion with it.
watch([() => gist.value?.reprocessState, () => gist.value?.suggestion?.id], ([state, id], [stateBefore, idBefore]) => {
    if (stateBefore === 'pending' && state === 'none') announce('The new gist is there.')
    else if (stateBefore === 'pending' && state === 'failed') announce('The gist could not be made again.')
    else if (id && idBefore && id !== idBefore) announce('The new suggestion is there.')
})
watch(
    () => gist.value?.suggestionState,
    (now, before) => {
        if (before && now === 'failed') announce('Winnow could not make a new suggestion.')
    },
)

const root = useTemplateRef('root')
const place = keepPlace(
    root,
    '.gist > :not(.suggestion, .moments, .fold), .suggestion > :not(.rating), .rating > *, .moments > :not(ol), .moment, ' +
        '.fold > h2, .fold-content > :not(ol, .basis, .moments), .basis > *, .transcript li',
    {
        scrolledByOwner: () => look(),
        // While a video fills the screen, the page has another size too, but nobody sees it. It shall be where it was afterwards. On an
        // iPhone the browser does not know this property.
        foundAgain: () => {
            if (!document.fullscreenElement) void follow()
        },
    },
)

// On a phone the player takes its room from the text when it comes, and gives it back when it goes (006 FR-013). The line whose time was
// pressed stays where it is on the screen, or else what is read. In a column of its own the player changes nothing in the text.
const isPlayed = computed(() => player.isOpen(props.id))
let pressed: Element | null = null
const press = (event: Event) => (pressed = (event.target as Element).closest('.moment, .transcript li'))
watch(
    isPlayed,
    (played) => {
        if (played && playerPlace.value === 'above') return // it is brought into sight instead
        if (layout.value === 'phone') void place.keepOnScreen(played ? pressed : null, drawn)
    },
    { flush: 'sync' }, // while everything still stands where it was
)
/** So early, Vue does not know yet that there is something to draw, and `nextTick` alone would not wait for it. */
const drawn = () => Promise.resolve().then(() => nextTick())
/** Above the text it scrolls with it, and YouTube wants a player to be in sight when it is told to play (research R12). */
player.beforeStart = async () => {
    await nextTick()
    if (playerPlace.value === 'above') await place.goToTop()
}

// While it plays, the page goes on with the key points, as long as the owner has the current one in sight (006 FR-019, FR-020).
const entries = computed(() => (gist.value ? toRead(gist.value) : []))
const current = computed(() => (isPlayed.value ? currentOf(entries.value, player) : -1))
const isAway = ref(false)
const currentBlock = () => root.value?.querySelector('.moment[aria-current]') ?? null
function look() {
    const block = currentBlock()
    isAway.value = block !== null && !place.isInSight(block)
}
watch(
    () => entries.value[current.value], // a new gist can have another one at the same number
    (now, before) => (now && before ? follow() : look()),
    { flush: 'post' },
)
/** Also after the window was turned, when the place in the text was found again. */
async function follow() {
    const block = currentBlock()
    if (block && !isAway.value) await place.show(block)
    look()
}
async function goBack() {
    const block = currentBlock()!
    block.querySelector<HTMLElement>('.time')!.focus({ preventScroll: true }) // the button goes away
    await place.goTo(block)
    look()
}

// On a phone the transcript is closed until a key point or an address leads into it.
const isOpen = ref(false)
watch(
    wantedMoment,
    (wanted) => {
        if (wanted !== null) isOpen.value = true
    },
    { immediate: true },
)
async function goToTranscript(seconds: number) {
    if (momentOf(route.hash) === seconds) wantedMoment.value = seconds
    else await router.push({ hash: `#t${seconds}` })
}
</script>

<template>
    <article ref="root" class="gist" @click.capture="press">
        <template v-if="isGone">
            <h1 tabindex="-1">This gist was deleted</h1>
            <p>Go back to the <RouterLink to="/">library</RouterLink>.</p>
        </template>
        <template v-else-if="!item">
            <template v-if="isNotThere()">
                <h1 tabindex="-1">There is no such gist</h1>
                <p>Go back to the <RouterLink to="/">library</RouterLink>.</p>
            </template>
            <Failed v-else-if="error" what="This gist could not be loaded." :problem="error" @again="refetch()" />
            <Loading v-else />
        </template>
        <template v-else>
            <GistHead :item="item" />
            <Suggestion v-if="item.status === 'done' && gist" :item-id="id" :gist="gist" />
            <VideoPicture v-if="layout === 'phone' && !isPlayed" :item="item" />
            <template v-if="item.status === 'failed'">
                <section class="note failed stack">
                    <h2>{{ statusWords(item.status) }}</h2>
                    <Failure :item="item" />
                </section>
            </template>
            <p v-else-if="item.status !== 'done'" class="note">{{ statusWords(item.status) }}</p>
            <template v-else-if="gist">
                <section class="tldr">
                    <h2>TL;DR</h2>
                    <p>{{ gist.tldr }}</p>
                </section>
                <Moments
                    title="Key points"
                    :entries="entries"
                    :item="item"
                    :current="current"
                    :is-paused="player.phase === 'paused'"
                    @transcript="goToTranscript"
                />
                <Notes :gist="gist" />
                <Fold v-if="layout === 'phone'" v-model:open="isOpen" :title="transcriptTitle(gist.captions)">
                    <Transcript :item="item" />
                </Fold>
                <AboutGist :item="item" :gist="gist" />
                <SuggestAgain
                    v-if="gist.suggestion && gist.suggestionState !== 'failed'"
                    :item-id="id"
                    :state="gist.suggestionState"
                    :is-reprocessing="gist.reprocessState === 'pending'"
                />
            </template>
            <Failed v-else-if="error" what="This gist could not be loaded." :problem="error" @again="refetch()" />
            <Loading v-else />
            <div class="gist-end">
                <ReprocessGist v-if="item.status === 'done' && gist" :item-id="id" :gist="gist" />
                <DeleteGist :item="item" />
            </div>
        </template>
    </article>
    <BackToNow :seconds="isAway ? (entries[current]?.startSeconds ?? null) : null" @back="goBack" />
</template>

<style>
.gist {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 1.25rem;
    max-width: var(--reading);
    margin: 0 auto;
    padding: 1.25rem 1rem 0.75rem; /* below it is the room of "Back to now" */
}
.tldr {
    display: grid;
    gap: 0.25rem;
}
.tldr p {
    font-size: 1.0625rem;
}
.gist-end {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 0.75rem;
    padding-top: 1rem;
    border-top: 1px solid var(--wn-line);
}
</style>
