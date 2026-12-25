<script setup lang="ts">
import { onMounted, ref, useTemplateRef, watch } from 'vue'
import { useLibrary } from '../api/queries'
import { keepPlace } from '../layout/place'
import Ask from '../parts/Ask.vue'
import { nameOf } from '../text/format'
import LibraryList from './LibraryList.vue'
import { followWithOlder } from './older'

/** The library beside a gist on a tablet: the same items as pictures, and the full list over the page when it is wanted. */
const props = defineProps<{ openId: string }>()
const library = useLibrary()
const { rows } = library
const isOpen = ref(false)

const root = useTemplateRef('root')
const place = keepPlace(root, '.strip-item')
followWithOlder(useTemplateRef('end'), library)
// It is only there with a gist, so it starts at that one and not at the newest. On a visit by address the rows come later.
let hasStarted = false
function start() {
    if (hasStarted || rows.value.length === 0) return
    hasStarted = true
    const current = root.value!.querySelector('[aria-current]')
    if (current && rows.value.findIndex((item) => item.id === props.openId) > 5) void place.goTo(current)
}
onMounted(start)
watch(rows, start, { flush: 'post' })

function closeAfterChoosing(event: MouseEvent) {
    if ((event.target as Element).closest('a')) isOpen.value = false
}
</script>

<template>
    <div ref="root" class="strip">
        <button
            class="strip-button"
            type="button"
            aria-haspopup="dialog"
            aria-label="Show the list"
            @click="isOpen = true"
        >
            <svg aria-hidden="true" viewBox="0 0 16 16" width="18" height="18"><path d="M2 4h12M2 8h12M2 12h12" /></svg>
        </button>
        <ul aria-label="Your videos">
            <li v-for="item in rows" :key="item.id" class="strip-item">
                <RouterLink :to="`/items/${item.id}`" :aria-current="item.id === openId ? 'page' : undefined">
                    <img
                        :src="item.video.thumbnailUrl ?? undefined"
                        :alt="nameOf(item.video)"
                        :title="nameOf(item.video)"
                        width="56"
                        height="44"
                        loading="lazy"
                    />
                </RouterLink>
            </li>
        </ul>
        <div ref="end" class="library-end" aria-hidden="true"></div>
        <Ask v-if="isOpen" class="list-dialog" data-scrolls title="Library" close="Close" @close="isOpen = false">
            <div @click="closeAfterChoosing"><LibraryList :open-id="openId" /></div>
        </Ask>
    </div>
</template>

<style>
.strip {
    position: relative;
    padding: 0.5rem;
}
.strip-button {
    width: 56px;
    margin-bottom: 0.5rem;
    padding: 0;
}
.strip-button svg {
    fill: none;
    stroke: currentColor;
    stroke-width: 1.6;
    stroke-linecap: round;
}
.strip-item {
    height: 52px;
}
.strip-item :is(a, img) {
    display: block;
    width: 56px;
    height: 44px;
    border-radius: 0.375rem;
}
.strip-item img {
    overflow: hidden; /* the title of a picture that did not come stays in its place */
    background: var(--wn-line);
    font-size: 0.625rem;
    object-fit: cover;
}
.strip-item a[aria-current] {
    outline: 3px solid var(--wn-now-ring);
    outline-offset: 1px;
}
.strip-item a:focus-visible {
    outline: 3px solid var(--wn-text);
    outline-offset: 1px;
}
.ask.list-dialog {
    inset: 0 auto 0 0;
    align-content: start;
    gap: 0;
    width: min(24rem, 100vw);
    height: 100dvh;
    max-height: none;
    margin: 0;
    padding: 0;
    border-width: 0 1px 0 0;
    border-radius: 0;
}
.list-dialog .ask-head {
    position: sticky;
    top: 0;
    z-index: 1;
    padding: 0.25rem 0.5rem 0.25rem 1rem;
    border-bottom: 1px solid var(--wn-line);
    background: var(--wn-surface);
}
</style>
