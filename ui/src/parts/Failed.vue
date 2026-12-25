<script setup lang="ts">
/** Something could not be loaded or done: why, in plain words, and another try. */
defineProps<{ what: string; problem: Error | null }>()
const emit = defineEmits<{ again: [] }>()
</script>

<template>
    <div class="note failed stack" role="alert">
        <p>{{ what }} {{ problem?.message }}</p>
        <button type="button" @click="emit('again')">Try again</button>
    </div>
</template>
