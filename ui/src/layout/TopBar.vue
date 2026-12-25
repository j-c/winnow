<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { live } from '../api/queries'
import AddLink from '../library/AddLink.vue'
import { canSignOut, signOut } from '../state/session'
import { useTask } from '../state/task'
import { layout } from './layout'

const route = useRoute()
const isMissed = live.isMissed
const signingOut = useTask(signOut)
const wayBack = computed(() => layout.value === 'phone' && route.name === 'gist')
const hasField = computed(() => layout.value !== 'phone' && (route.name === 'library' || route.name === 'gist'))
</script>

<template>
    <header class="bar">
        <RouterLink v-if="wayBack" class="brand back" to="/">
            <svg aria-hidden="true" viewBox="0 0 12 12" width="14" height="14"><path d="M8 1L3 6l5 5" /></svg>
            Library
        </RouterLink>
        <RouterLink v-else class="brand" to="/">Winnow</RouterLink>
        <AddLink v-if="hasField" in-bar />
        <p class="bar-notice small error" role="status">{{ isMissed ? 'No connection. Trying again…' : '' }}</p>
        <p v-if="signingOut.problem" class="bar-notice small error" role="alert">
            Not signed out. {{ signingOut.problem.message }}
        </p>
        <nav class="bar-links" aria-label="Winnow">
            <RouterLink class="button quiet" to="/taste">Taste</RouterLink>
            <button v-if="canSignOut" class="quiet" type="button" @click="signingOut.run()">Sign out</button>
        </nav>
    </header>
</template>

<style>
.back {
    gap: 0.375rem;
    font-size: 1rem;
    font-weight: 600;
}
.back svg {
    fill: none;
    stroke: currentColor;
    stroke-width: 2;
}
.bar-notice {
    margin-left: auto;
    line-height: 1.2;
    text-align: right;
}
.bar-links {
    display: flex;
}
</style>
