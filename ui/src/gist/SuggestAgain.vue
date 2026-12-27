<script setup lang="ts">
import { suggestAgain } from '../api/items'
import type { Gist } from '../api/types'
import { useTask } from '../state/task'

/** Has the suggestion made again (003 FR-017). A gist that is reprocessed gets a new one anyway. */
const props = defineProps<{ itemId: string; state: Gist['suggestionState']; isReprocessing: boolean }>()
const asking = useTask(() => suggestAgain(props.itemId))
</script>

<template>
    <div class="actions">
        <button
            type="button"
            :aria-disabled="asking.busy || state === 'pending' || isReprocessing"
            @click="state === 'ready' && !isReprocessing && asking.run()"
        >
            Suggest again
        </button>
        <span v-if="asking.problem" class="error" role="alert">{{ asking.problem.message }}</span>
    </div>
</template>
