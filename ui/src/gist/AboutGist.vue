<script setup lang="ts">
import { computed } from 'vue'
import type { Gist, ItemSummary } from '../api/types'
import Fold from '../parts/Fold.vue'
import { languageName, moment } from '../text/format'
import Basis from './Basis.vue'
import Moments from './Moments.vue'

/** How the gist was made, and from what: nothing that one has to read to use it, so it is closed at first. */
const props = defineProps<{ item: ItemSummary; gist: Gist }>()

const facts = computed(() => {
    const { item, gist } = props
    const by = ({ model, provider }: { model: string; provider: string }) => `${model} (${provider})`
    return [
        ['Added', moment(item.createdAt)],
        ['Processed', moment(gist.createdAt)],
        ['Gist by', `${by(gist)}, in ${languageName(gist.language)}`],
        ...(gist.suggestion ? [['Suggestion by', by(gist.suggestion)]] : []),
    ]
})
</script>

<template>
    <Fold class="about" title="About this gist">
        <dl class="facts">
            <div v-for="[name, value] in facts" :key="name">
                <dt class="muted">{{ name }}</dt>
                <dd>{{ value }}</dd>
            </div>
        </dl>
        <Basis v-if="gist.suggestion" :suggestion="gist.suggestion" />
        <Moments
            v-if="gist.additions"
            title="What watching adds"
            :level="3"
            :entries="gist.additions"
            :item-id="item.id"
            nothing="Watching adds nothing beyond this gist."
        />
    </Fold>
</template>

<style>
.about > .fold-content:not([hidden]) {
    gap: 1.25rem;
    padding-top: 0.375rem;
}
.facts {
    display: grid;
    gap: 0.25rem;
}
.facts > div {
    display: grid;
    grid-template-columns: 7.5rem minmax(0, 1fr);
    gap: 0.75rem;
}
.facts dd {
    margin: 0;
}
</style>
