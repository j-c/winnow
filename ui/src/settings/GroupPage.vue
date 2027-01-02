<script setup lang="ts">
import { useTemplateRef } from 'vue'
import { layout } from '../layout/layout'
import { keepPlace } from '../layout/place'
import { useTitle } from '../title'
import { groupOf } from './groups'

/**
 * One group of the settings, `/settings/{group}` (spec 010, contracts/ui.md). Its address only matches the groups that there are
 * (routes.ts), and each is a page anew (SettingsFrame.vue), so the group does not change while this is there.
 */
const props = defineProps<{ group: string }>()
const shown = groupOf(props.group)!
useTitle(shown.title)
keepPlace(
    useTemplateRef('root'),
    '.settings-group > :is(h1, .settings-up), .settings-sections > p, section > :is(h2, h3, p), .description > *',
)
</script>

<template>
    <main id="content" ref="root" class="page settings-group" tabindex="-1">
        <!-- On larger screens the list of groups stands beside the group. -->
        <p v-if="layout === 'phone'" class="settings-up small"><RouterLink to="/settings">All settings</RouterLink></p>
        <h1 tabindex="-1">{{ shown.title }}</h1>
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
