<script setup lang="ts">
import { computed } from 'vue'
import { reprocess } from '../api/items'
import type { Gist } from '../api/types'
import { useTask } from '../state/task'

/** Has the whole gist made again (005 FR-019). It does not ask first: the old gist stays until the new one is there. */
const props = defineProps<{ itemId: string; gist: Gist }>()
const asking = useTask(() => reprocess(props.itemId))
const isPending = computed(() => props.gist.reprocessState === 'pending')
</script>

<template>
    <p v-if="isPending" class="note reprocess-note">Making this gist again… You can go on reading this one.</p>
    <p v-else-if="gist.reprocessFailure" class="note failed reprocess-note">
        This gist could not be made again. {{ gist.reprocessFailure.message }}
    </p>
    <!-- One button for all states, so that it keeps the focus. -->
    <button type="button" :aria-disabled="asking.busy || isPending" @click="!isPending && asking.run()">
        {{ gist.reprocessState === 'failed' ? 'Try again' : 'Reprocess' }}
    </button>
    <p v-if="asking.problem" class="error" role="alert">{{ asking.problem.message }}</p>
</template>

<style>
.reprocess-note {
    flex: 1 0 100%;
}
</style>
