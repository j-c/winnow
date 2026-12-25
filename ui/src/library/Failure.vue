<script setup lang="ts">
import { retry } from '../api/items'
import type { ItemSummary } from '../api/types'
import { useTask } from '../state/task'

/** Why there is no gist, and another try when that can help. */
const props = defineProps<{ item: ItemSummary }>()
const retrying = useTask(() => retry(props.item.id))
</script>

<template>
    <p class="error">{{ item.failure?.message }}</p>
    <div v-if="item.failure?.retryable" class="actions">
        <button type="button" :aria-disabled="retrying.busy" @click="retrying.run()">Retry</button>
        <span v-if="retrying.problem" class="error" role="alert">{{ retrying.problem.message }}</span>
    </div>
</template>
