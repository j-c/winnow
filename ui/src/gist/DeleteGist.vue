<script setup lang="ts">
import { nextTick, ref, useTemplateRef } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { deleteItem } from '../api/items'
import type { ItemSummary } from '../api/types'
import { announce } from '../layout/announce'
import Ask from '../parts/Ask.vue'
import { useTask } from '../state/task'
import { nameOf, verdictWord } from '../text/format'

/** Deletes a gist after a question that names it, and says what stays of a rated one. */
const props = defineProps<{ item: ItemSummary; compact?: boolean }>()
const route = useRoute()
const router = useRouter()
const asking = ref(false)
const forget = ref(false)
const button = useTemplateRef('button')

const deleting = useTask(async () => {
    const isOpen = route.name === 'gist' && route.params['id'] === props.item.id
    const row = button.value?.closest('li')
    const neighbour = (row?.nextElementSibling ?? row?.previousElementSibling)?.querySelector('a')
    await deleteItem(props.item.id, forget.value)
    asking.value = false
    announce(`Deleted: ${nameOf(props.item.video)}`)
    if (isOpen) return router.replace('/')
    await nextTick()
    // The button is gone together with its row, so the focus goes to the next one.
    if (document.activeElement === document.body) neighbour?.focus({ preventScroll: true })
})
function ask() {
    forget.value = false
    deleting.problem = null
    asking.value = true
}
</script>

<template>
    <button
        v-if="compact"
        ref="button"
        class="quiet"
        type="button"
        :aria-label="`Delete “${nameOf(item.video)}”`"
        @click="ask"
    >
        <svg class="bin" aria-hidden="true" viewBox="0 0 16 16" width="18" height="18">
            <path d="M2.5 4h11M6 4V2.5h4V4M4 4l.7 9.5h6.6L12 4M6.7 6.5v4.5M9.3 6.5v4.5" />
        </svg>
    </button>
    <button v-else class="danger" type="button" @click="ask">Delete</button>
    <Ask v-if="asking" :title="`Delete “${nameOf(item.video)}”?`" stay="Cancel" @close="asking = false">
        <template v-if="item.ownersVerdict">
            <p>
                This removes the gist from your library. <strong>Your rating is kept</strong> (you said:
                {{ verdictWord(item.ownersVerdict) }}), so that Winnow can learn from it, together with what it was
                given on: the title and link, the channel, the gist, the captions and the suggestions. If you submit the
                video again, the new gist gets your rating.
            </p>
            <label class="check"><input v-model="forget" type="checkbox" />Forget my rating as well</label>
        </template>
        <p v-else>
            This removes the gist and its transcript from Winnow. You can submit the video again later and it will be
            processed afresh.
        </p>
        <p v-if="deleting.problem" class="error" role="alert">Not deleted. {{ deleting.problem.message }}</p>
        <template #choice>
            <button class="danger" type="button" :aria-disabled="deleting.busy" @click="deleting.run()">Delete</button>
        </template>
    </Ask>
</template>

<style>
.bin {
    fill: none;
    stroke: currentColor;
    stroke-width: 1.3;
    stroke-linecap: round;
    stroke-linejoin: round;
}
</style>
