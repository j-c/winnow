<script setup lang="ts">
import { build } from '../state/session'
import { addressOf, groups } from './groups'

/**
 * The groups of the settings (spec 010, contracts/ui.md): on a phone the whole page, each with a line on what is in it, and at the end,
 * small and grey, which Winnow this is; on larger screens a row of tabs above the open group, with their names only.
 */
defineProps<{ brief?: boolean }>()
</script>

<template>
    <ul class="settings-list" :class="{ brief }">
        <li v-for="group in groups" :key="group.id">
            <RouterLink :to="addressOf(group)">
                <span class="settings-list-text">
                    <span class="settings-list-title" :data-title="group.title">{{ group.title }}</span>
                    <span v-if="!brief" class="muted small">{{ group.summary }}</span>
                </span>
                <svg v-if="!brief" aria-hidden="true" viewBox="0 0 12 12" width="12" height="12">
                    <path d="M4 2l4 4-4 4" />
                </svg>
            </RouterLink>
        </li>
    </ul>
    <p v-if="build && !brief" class="settings-build muted small">{{ build }}</p>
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

/* Above the open group: tabs, with a line under the open one. */
.settings-list.brief {
    display: flex;
    gap: 0.25rem;
    border-bottom: 1px solid var(--wn-line);
}
.settings-list.brief li {
    flex: none;
}
.settings-list.brief a {
    margin-bottom: -1px; /* the line of the open tab lies on that of the row */
    padding: 0.25rem 0.875rem;
    border-bottom: 2px solid transparent;
    color: var(--wn-text-muted);
}
.settings-list.brief a:hover {
    border-bottom-color: var(--wn-line);
    color: var(--wn-text);
}
.settings-list.brief a[aria-current='page'] {
    border-bottom-color: var(--wn-text);
    color: var(--wn-text);
}
.settings-list.brief .settings-list-title {
    display: inline-flex;
    flex-direction: column;
    font-weight: 500;
}
/* As wide as when it is bold, so that no tab moves when another is chosen. */
.settings-list.brief .settings-list-title::after {
    height: 0;
    overflow: hidden;
    visibility: hidden;
    font-weight: 600;
    content: attr(data-title) / '';
}
.settings-list.brief [aria-current='page'] .settings-list-title {
    font-weight: 600;
}
.settings-list.brief a:focus-visible {
    outline-offset: -3px;
}
.settings-build {
    padding-top: 1rem;
}
</style>
