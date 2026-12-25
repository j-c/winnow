<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue'

/** Says that something loads, but only when it takes a moment: a word that flashes up is worse than none. */
const late = ref(false)
let timer: ReturnType<typeof setTimeout>
onMounted(() => (timer = setTimeout(() => (late.value = true), 300)))
onUnmounted(() => clearTimeout(timer))
</script>

<template>
    <p class="loading muted" role="status">{{ late ? 'Loading…' : '' }}</p>
</template>

<style>
.loading {
    min-height: 3rem;
    padding: 0.75rem 0;
}
</style>
