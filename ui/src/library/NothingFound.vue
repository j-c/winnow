<script setup lang="ts">
/** Nothing fits what is searched for. The library itself is not empty, so nothing is said about adding a video. */
const emit = defineEmits<{ clear: [] }>()
</script>

<template>
    <div class="nothing-found">
        <p>No gist fits this search.</p>
        <button type="button" @click="emit('clear')">Clear the search</button>
    </div>
</template>

<style>
.nothing-found {
    display: grid;
    gap: 0.75rem;
    justify-items: start;
    padding: 1rem;
}
</style>
