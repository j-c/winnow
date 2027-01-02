<script setup lang="ts">
import { build } from '../state/session'
import { addressOf, groups } from './groups'

/**
 * The groups of the settings (spec 010, contracts/ui.md): on a phone the whole page, each with a line on what is in it; on larger screens
 * the column beside the open group, with their names only. At the end, small and grey, which Winnow this is.
 */
defineProps<{ brief?: boolean }>()
</script>

<template>
    <ul class="settings-list" :class="{ brief }">
        <li v-for="group in groups" :key="group.id">
            <RouterLink :to="addressOf(group)">
                <span class="settings-list-text">
                    <span class="settings-list-title">{{ group.title }}</span>
                    <span v-if="!brief" class="muted small">{{ group.summary }}</span>
                </span>
                <svg v-if="!brief" aria-hidden="true" viewBox="0 0 12 12" width="12" height="12">
                    <path d="M4 2l4 4-4 4" />
                </svg>
            </RouterLink>
        </li>
    </ul>
    <p v-if="build" class="settings-build muted small">{{ build }}</p>
</template>

<style>
.settings-list {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
}
.settings-list a {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    min-height: var(--target);
    text-decoration: none;
}
.settings-list-text {
    display: grid;
    flex: 1;
    gap: 0.125rem;
}
.settings-list-title {
    font-weight: 600;
}

/* On a phone: a card with one row for each group. */
.settings-list:not(.brief) {
    border: 1px solid var(--wn-line);
    border-radius: var(--radius);
    background: var(--wn-surface);
}
.settings-list:not(.brief) li + li {
    border-top: 1px solid var(--wn-line);
}
.settings-list:not(.brief) a {
    min-height: 3.75rem;
    padding: 0.625rem 1rem;
}
.settings-list:not(.brief) a:focus-visible {
    border-radius: var(--radius);
}
.settings-list svg {
    flex: none;
    fill: none;
    stroke: var(--wn-text-muted);
    stroke-width: 2;
}

/* Beside the open group: its name stands out, the others are quiet. */
.settings-list.brief {
    gap: 0.125rem;
}
.settings-list.brief a {
    padding: 0.375rem 0.75rem;
    border-radius: var(--radius);
}
.settings-list.brief a:hover {
    background: var(--wn-surface);
}
.settings-list.brief a[aria-current='page'] {
    background: var(--wn-surface);
    box-shadow: inset 3px 0 0 var(--wn-text);
}
.settings-list.brief .settings-list-title {
    font-weight: 400;
}
.settings-list.brief [aria-current='page'] .settings-list-title {
    font-weight: 600;
}
.settings-build {
    padding-top: 1rem;
}
.brief + .settings-build {
    padding-inline: 0.75rem;
}
</style>
