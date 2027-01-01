<script setup lang="ts">
import { computed } from 'vue'
import { layout } from '../layout/layout'
import SettingsList from './SettingsList.vue'

/**
 * The frame of the settings (spec 010, contracts/ui.md). On larger screens the list of groups stays beside the open group, so that
 * one moves from group to group in one press. On a phone the list is a page of its own, the start of the settings.
 */
const isBeside = computed(() => layout.value !== 'phone')
</script>

<template>
    <div class="settings" :class="{ beside: isBeside }">
        <nav v-if="isBeside" class="settings-nav" aria-label="Settings">
            <p class="settings-nav-title muted small">Settings</p>
            <SettingsList brief />
        </nav>
        <!-- Each group anew, with its own place: what one had read in another says nothing about this one. -->
        <RouterView v-slot="{ Component, route }"><component :is="Component" :key="route.path" /></RouterView>
    </div>
</template>

<style>
.settings.beside {
    display: grid;
    grid-template-columns: 14rem minmax(0, var(--reading));
    justify-content: center;
    gap: 2.5rem;
    padding: 1.5rem 1rem 3rem;
}
.settings.beside > .page {
    margin: 0;
    padding: 0;
}
.settings-nav {
    position: sticky;
    top: calc(var(--bar) + 1.5rem);
    align-self: start;
}
.settings-nav-title {
    padding: 0 0.75rem 0.5rem;
    font-weight: 600;
}
</style>
