<script setup lang="ts">
import { useTemplateRef, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { keepPlace } from '../layout/place'
import { layout } from '../layout/layout'
import { useTitle } from '../title'
import { addressOf, firstGroup } from './groups'
import SettingsList from './SettingsList.vue'

/**
 * `/settings` on a phone: the list of the groups. A larger screen has the groups as tabs above the open one, so there this address is
 * the first group (routes.ts), also when a phone's window becomes wider.
 */
const router = useRouter()
const route = useRoute()
// Only while it is open: the settings may stay aside while another page is (SettingsFrame.vue).
const isOpen = () => route.name === 'settings'
watch(layout, (now) => now !== 'phone' && isOpen() && void router.replace(addressOf(firstGroup)))
useTitle(() => (isOpen() ? 'Settings' : undefined))
keepPlace(useTemplateRef('root'), '.settings-home > h1, .settings-list li, .settings-build')
</script>

<template>
    <main id="content" ref="root" class="page settings-home" tabindex="-1">
        <h1 tabindex="-1">Settings</h1>
        <SettingsList />
    </main>
</template>

<style>
.settings-home {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 1rem;
}
</style>
