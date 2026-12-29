<script setup lang="ts">
import { computed, onMounted, toRef, useTemplateRef, watch } from 'vue'
import { library, useItem } from '../api/queries'
import { keepPlace } from '../layout/place'
import { player } from '../player/player'
import { transcriptTitle } from '../text/format'
import BackToNow from './BackToNow.vue'
import { useFollow } from './follow'
import Transcript from './Transcript.vue'

/** The transcript in a column of its own, always open (FR-021). An item without a gist has none. */
const props = defineProps<{ id: string }>()
const { data: item } = useItem(toRef(props, 'id'))
const captions = computed(() => (library.isMissed(props.id) ? null : item.value?.gist?.captions))
const place = keepPlace(useTemplateRef('root'), '.transcript li', {
    scrolledByOwner: () => following.look(),
    foundAgain: () => void following.goOn(),
})

// It goes along with the video, also from somewhere else as soon as the owner sends the video to another moment (007 FR-021).
const text = useTemplateRef('text')
const following = useFollow(place, [() => text.value?.reading])
const { away } = following
const start = () => {
    if (player.isOpen(props.id)) void following.start()
}
onMounted(start) // it may play already when a phone becomes a tablet
watch(() => player.presses, start, { flush: 'post' })
</script>

<template>
    <div ref="root" class="transcript-in-column">
        <template v-if="item && captions">
            <h2>{{ transcriptTitle(captions) }}</h2>
            <Transcript ref="text" :item="item" @went="following.look()" />
        </template>
    </div>
    <BackToNow :seconds="away" @back="following.goBack()" />
</template>

<style>
.transcript-in-column {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.75rem;
    max-width: var(--reading);
    margin: 0 auto;
    padding: 1.25rem 1rem 0.75rem; /* below it is the room of "Back to now" */
}
</style>
