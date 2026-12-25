<script setup lang="ts">
import { computed, toRef, useTemplateRef } from 'vue'
import { library, useItem } from '../api/queries'
import { keepPlace } from '../layout/place'
import { transcriptTitle } from '../text/format'
import Transcript from './Transcript.vue'

/** The transcript in a column of its own, always open (FR-021). An item without a gist has none. */
const props = defineProps<{ id: string }>()
const { data: item } = useItem(toRef(props, 'id'))
const captions = computed(() => (library.isMissed(props.id) ? null : item.value?.gist?.captions))
keepPlace(useTemplateRef('root'), '.transcript li')
</script>

<template>
    <div ref="root" class="transcript-in-column">
        <template v-if="item && captions">
            <h2>{{ transcriptTitle(captions) }}</h2>
            <Transcript :item="item" />
        </template>
    </div>
</template>

<style>
.transcript-in-column {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.75rem;
    max-width: var(--reading);
    margin: 0 auto;
    padding: 1.25rem 1rem 3rem;
}
</style>
