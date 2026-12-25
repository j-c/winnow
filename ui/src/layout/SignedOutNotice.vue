<script setup lang="ts">
import { useRoute } from 'vue-router'
import { keepsWords } from '../state/session'

/** The session has ended while there are words that are not saved. After signing in elsewhere this page goes on by itself. */
const route = useRoute()
</script>

<template>
    <div v-if="keepsWords" class="signed-out" role="alert">
        <p>
            <strong>You have been signed out.</strong> What you typed is still here. Sign in again in a new tab, then
            come back and save it.
        </p>
        <a class="button primary" :href="route.fullPath" target="_blank" rel="noopener">Sign in</a>
    </div>
</template>

<style>
.signed-out {
    position: sticky; /* always in sight, and with a place of its own at the end of the page, so that it covers nothing for good */
    bottom: 0;
    z-index: 15;
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem 1rem;
    align-items: center;
    justify-content: center;
    padding: 0.75rem 1rem;
    border-top: 2px solid var(--wn-danger);
    background: var(--wn-surface);
}
:root:has(.signed-out),
:root:has(.signed-out) [data-scrolls] {
    scroll-padding-bottom: 10rem; /* what gets the focus is not brought into sight behind it */
}
.signed-out p {
    flex: 0 1 36rem;
}
</style>
