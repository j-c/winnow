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
const props = defineProps<{ item: ItemSummary }>()
const emit = defineEmits<{ close: [] }>()
const route = useRoute()
const router = useRouter()
const forget = ref(false)
const question = useTemplateRef('question')

const deleting = useTask(async () => {
    const isOpen = route.name === 'gist' && route.params['id'] === props.item.id
    const row = (question.value!.$el as Element).closest('li')
    const neighbour = (row?.nextElementSibling ?? row?.previousElementSibling)?.querySelector('a')
    await deleteItem(props.item.id, forget.value)
    emit('close')
    announce(`Deleted: ${nameOf(props.item.video)}`)
    if (isOpen) return router.replace('/')
    await nextTick()
    // The button is gone together with its row, so the focus goes to the next one.
    if (document.activeElement === document.body) neighbour?.focus({ preventScroll: true })
})
</script>

<template>
    <Ask ref="question" :title="`Delete “${nameOf(item.video)}”?`" stay="Cancel" @close="emit('close')">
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
