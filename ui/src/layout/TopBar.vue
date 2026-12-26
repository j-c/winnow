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
    <header class="bar" :class="{ 'with-field': hasField }">
        <div class="bar-start">
            <RouterLink v-if="wayBack" class="brand back" to="/">
                <svg aria-hidden="true" viewBox="0 0 12 12" width="14" height="14"><path d="M8 1L3 6l5 5" /></svg>
                Library
            </RouterLink>
            <RouterLink v-else class="brand" to="/">Winnow</RouterLink>
            <p class="bar-notice small error" role="status">{{ isMissed ? 'No connection. Trying again…' : '' }}</p>
            <p v-if="signingOut.problem" class="bar-notice small error" role="alert">
                Not signed out. {{ signingOut.problem.message }}
            </p>
        </div>
        <AddLink v-if="hasField" in-bar />
        <nav class="bar-links" aria-label="Winnow">
            <RouterLink class="button quiet settings-link" to="/settings">
                <svg aria-hidden="true" viewBox="0 0 16 16" width="20" height="20">
                    <path
                        d="M6.6 3L6.8 1.2L9.2 1.2L9.4 3L10.6 3.5L12 2.4L13.6 4L12.5 5.4L13 6.6L14.8 6.8L14.8 9.2L13 9.4L12.5 10.6L13.6 12L12 13.6L10.6 12.5L9.4 13L9.2 14.8L6.8 14.8L6.6 13L5.4 12.5L4 13.6L2.4 12L3.5 10.6L3 9.4L1.2 9.2L1.2 6.8L3 6.6L3.5 5.4L2.4 4L4 2.4L5.4 3.5z"
                    />
                    <circle cx="8" cy="8" r="2.2" />
                </svg>
                <span :class="{ 'visually-hidden': layout === 'phone' }">Settings</span>
            </RouterLink>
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

/* The field stands in the middle of the bar. It leaves each side what the wider one needs, or it would be pushed out of the middle. */
.bar.with-field {
    display: grid;
    grid-template-columns: 1fr minmax(0, clamp(10rem, 100% - 26rem, 36rem)) 1fr;
}
.bar-start {
    display: flex;
    flex: 1;
    align-items: center;
    gap: 0.5rem;
    min-width: 0;
}
.bar-start .brand {
    flex: none;
}
.bar-notice {
    line-height: 1.2;
}
.bar-links {
    display: flex;
    justify-content: flex-end;
    margin-right: -0.625rem; /* the words end where the page does */
    white-space: nowrap;
}
.bar-links > * {
    padding-inline: 0.625rem;
}
.settings-link {
    position: relative;
    gap: 0.375rem;
}
.settings-link svg {
    fill: none;
    stroke: currentColor;
    stroke-width: 1.3;
    stroke-linejoin: round;
}
</style>
