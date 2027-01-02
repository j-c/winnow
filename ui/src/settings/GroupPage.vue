<script setup lang="ts">
import { useTemplateRef } from 'vue'
import { useRoute } from 'vue-router'
import { layout } from '../layout/layout'
import { keepPlace } from '../layout/place'
import { useTitle } from '../title'
import { groupOf, routeNameOf } from './groups'

/**
 * One group of the settings, `/settings/{group}` (spec 010, contracts/ui.md). Only the groups that there are have an address (routes.ts),
 * and each is a page anew, or one that stays aside while another is open (SettingsFrame.vue), so its group never changes.
 */
const props = defineProps<{ group: string }>()
const shown = groupOf(props.group)!
const route = useRoute()
useTitle(() => (route.name === routeNameOf(shown) ? shown.title : undefined))
const blocks = [
    '.settings-group > :is(h1, .settings-up)',
    '.settings-sections > p',
    'section > :is(h2, h3, p)',
    '.description > *',
    '.rated',
]
keepPlace(useTemplateRef('root'), blocks.join(', '))
</script>

<template>
    <main id="content" ref="root" class="page settings-group" tabindex="-1">
        <!-- On larger screens the tabs of the groups stand above, and they name the group. -->
        <p v-if="layout === 'phone'" class="settings-up small"><RouterLink to="/settings">All settings</RouterLink></p>
        <h1 tabindex="-1" :class="{ 'visually-hidden': layout !== 'phone' }">{{ shown.title }}</h1>
        <component :is="shown.content" />
    </main>
</template>

<style>
.settings-group,
.settings-sections {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 1rem;
}
.settings-sections > section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.75rem;
    padding-top: 1.25rem;
    border-top: 1px solid var(--wn-line);
}
/* A part of a part, such as one way of adding videos. */
.settings-sections section section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.75rem;
    padding-top: 0.5rem;
}
/* The way up, above a heading: small, and still large enough to press. */
.settings-up {
    margin-block: -0.75rem -1rem;
}
.settings-up a {
    display: inline-flex;
    align-items: center;
    min-height: var(--target);
}
.as-written {
    white-space: pre-line;
}
</style>
