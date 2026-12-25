<script setup lang="ts">
import { layout } from '../layout/layout'
import AddLink from './AddLink.vue'
import LibraryList from './LibraryList.vue'
import Strip from './Strip.vue'

/**
 * The library in the left column, or as a page on a phone, where the field for a new link stands above it. On a tablet it steps back to a
 * strip while a gist is open. The list itself stays all the time, so that it is where it was when it comes back.
 */
defineProps<{ openId?: string | undefined }>()
</script>

<template>
    <template v-if="layout === 'phone'">
        <h1 class="visually-hidden" tabindex="-1">Library</h1>
        <div class="library-add"><AddLink /></div>
    </template>
    <Strip v-if="layout === 'tablet' && openId !== undefined" :open-id="openId" />
    <LibraryList v-show="layout !== 'tablet' || openId === undefined" :open-id="openId" />
</template>

<style>
.library-add {
    padding: 1rem;
    border-bottom: 1px solid var(--wn-line);
}
</style>
