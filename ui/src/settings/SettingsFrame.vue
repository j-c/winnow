<script setup lang="ts">
import { computed } from 'vue'
import { layout } from '../layout/layout'
import { build } from '../state/session'
import { keptNames } from './pages'
import SettingsList from './SettingsList.vue'

/**
 * The frame of the settings (spec 010, contracts/ui.md). On larger screens the groups are tabs above the open group, so that one moves
 * from group to group in one press. On a phone their list is a page of its own, the start of the settings.
 */
const isBeside = computed(() => layout.value !== 'phone')
</script>

<template>
    <div class="settings" :class="{ beside: isBeside }">
        <div v-if="isBeside" class="settings-head">
            <p class="settings-name">Settings</p>
            <nav class="settings-nav" aria-label="Settings"><SettingsList brief /></nav>
        </div>
        <!-- Each group anew, with its own place, but for those that are kept (groups.ts). -->
        <RouterView v-slot="{ Component, route }">
            <KeepAlive :include="keptNames"><component :is="Component" :key="route.path" /></KeepAlive>
        </RouterView>
        <p v-if="isBeside && build" class="settings-build muted small">{{ build }}</p>
    </div>
</template>

<style>
/* Groups of different lengths: the page must not move sideways when the scroll bar comes or goes. */
:root:has(.settings) {
    scrollbar-gutter: stable;
}
.settings.beside {
    max-width: var(--reading);
    margin: 0 auto;
    padding: 1.5rem 1rem 3rem;
}
.settings.beside > .page {
    margin: 0;
    padding: 1.5rem 0 0;
}
.settings-name {
    font-size: 1.375rem;
    font-weight: 600;
    line-height: 1.3;
}
.settings-nav {
    margin-top: 0.75rem;
    overflow-x: auto; /* more tabs than fit: they scroll, the page does not */
}
</style>
