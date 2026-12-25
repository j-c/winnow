<script setup lang="ts">
import { useLibrary } from '../api/queries'
import NothingYet from './NothingYet.vue'

/** Stands beside the list while no gist is chosen (FR-013a). Winnow never chooses one itself. */
const { rows, data } = useLibrary()
</script>

<template>
    <div v-if="data" class="start">
        <h1 tabindex="-1">{{ rows.length === 0 ? 'Your library is empty' : 'Choose a gist' }}</h1>
        <NothingYet v-if="rows.length === 0" />
        <p v-else>Choose a gist from the list, or paste a YouTube link at the top to get a new one.</p>
    </div>
</template>

<style>
.start {
    display: grid;
    gap: 0.5rem;
    max-width: 32rem;
    margin: 0 auto;
    padding: 20vh 1.5rem 3rem;
    text-align: center;
}
</style>
