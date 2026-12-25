<script setup lang="ts">
import { useId } from 'vue'
import type { Draft } from '../state/drafts'
import SaveButton from './SaveButton.vue'

/** Text that is saved only with its button (FR-025). */
defineProps<{ label: string; draft: Draft<string>; maxLength?: number; rows: number }>()
const id = useId()
</script>

<template>
    <div class="draft">
        <label :for="id">{{ label }}</label>
        <textarea
            :id="id"
            v-model="draft.value"
            :rows="rows"
            :maxlength="maxLength"
            :aria-describedby="$slots['help'] ? `${id}-help` : undefined"
        ></textarea>
        <p v-if="$slots['help']" :id="`${id}-help`" class="muted small"><slot name="help" /></p>
        <SaveButton :state="draft.state" :problem="draft.problem" @save="draft.save()"
            ><slot name="actions"
        /></SaveButton>
    </div>
</template>

<style>
.draft {
    display: grid;
    gap: 0.5rem;
    width: 100%;
}
</style>
