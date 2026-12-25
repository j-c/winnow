<script setup lang="ts">
import { computed } from 'vue'
import type { DraftState } from '../state/drafts'

/** Saves what is typed, and says whether it is saved (data-model.md, "Draft"). */
const props = defineProps<{ state: DraftState; problem?: string | null }>()
const emit = defineEmits<{ save: [] }>()

const words = computed(
    () =>
        ({
            none: '',
            saved: 'Saved',
            unsaved: 'Not saved yet',
            saving: 'Saving…',
            failed: `Not saved. ${props.problem ?? ''}`,
        })[props.state],
)
const canSave = computed(() => props.state === 'unsaved' || props.state === 'failed')
</script>

<template>
    <div class="save actions">
        <!-- Not disabled: the button would lose the focus the moment it was pressed. -->
        <button type="button" :class="{ primary: canSave }" :aria-disabled="!canSave" @click="canSave && emit('save')">
            Save
        </button>
        <slot />
        <span role="status" :class="['small', state === 'failed' ? 'error' : 'muted']">{{ words }}</span>
    </div>
</template>
