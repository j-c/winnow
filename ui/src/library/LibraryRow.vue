<script setup lang="ts">
import type { ItemSummary } from '../api/types'
import DeleteGist from '../gist/DeleteGist.vue'
import VerdictWord from '../parts/VerdictWord.vue'
import { clock, nameOf, statusWords } from '../text/format'
import Failure from './Failure.vue'

defineProps<{ item: ItemSummary; open: boolean }>()
</script>

<template>
    <li class="row" :class="{ current: open }">
        <img
            class="thumbnail"
            :src="item.video.thumbnailUrl ?? undefined"
            alt=""
            width="96"
            height="54"
            loading="lazy"
        />
        <div class="row-text">
            <!-- The whole row opens the gist: the link's area lies over it, under the buttons. -->
            <RouterLink class="row-link" :to="`/items/${item.id}`" :aria-current="open ? 'page' : undefined">{{
                nameOf(item.video)
            }}</RouterLink>
            <p v-if="item.video.channelName" class="muted small">
                {{ item.video.channelName
                }}{{ item.video.durationSeconds ? ` · ${clock(item.video.durationSeconds)}` : '' }}
            </p>
            <template v-if="item.status === 'failed'">
                <p class="small">{{ statusWords(item.status) }}</p>
                <Failure :item="item" />
            </template>
            <p v-else-if="item.status !== 'done'" class="small">{{ statusWords(item.status) }}</p>
            <p v-else-if="item.ownersVerdict" class="small">
                <VerdictWord whose="You" :verdict="item.ownersVerdict" />
            </p>
            <p v-else-if="item.verdict" class="row-verdict small">
                <VerdictWord whose="Suggestion" :verdict="item.verdict" />
                <span v-if="item.closeCall" class="muted">Close call</span>
            </p>
        </div>
        <DeleteGist :item="item" compact />
    </li>
</template>

<style>
.row {
    position: relative;
    display: grid;
    grid-template-columns: 96px minmax(0, 1fr) auto;
    gap: 0.75rem;
    align-items: start;
    padding: 0.75rem 0.25rem 0.75rem 1rem;
    border-bottom: 1px solid var(--wn-line);
    content-visibility: auto;
    contain-intrinsic-height: auto 6rem;
}
.row.current {
    padding-left: calc(1rem - 4px);
    border-left: 4px solid var(--wn-now-ring); /* for whoever cannot tell the colours apart */
    background: var(--wn-now-bg);
}
.thumbnail {
    display: block;
    width: 96px;
    height: 54px;
    border-radius: 0.375rem;
    background: var(--wn-line);
    object-fit: cover;
}
.row-text {
    display: grid;
    gap: 0.25rem;
    min-width: 0;
}
.row-link {
    font-weight: 600;
    line-height: 1.35;
    text-decoration: none;
}
.row-link::after {
    content: '';
    position: absolute;
    inset: 0;
}
.row-link:hover {
    text-decoration: underline;
}
.row-link:focus-visible {
    outline: none;
}
.row-link:focus-visible::after {
    outline: 3px solid var(--wn-now-ring);
    outline-offset: -3px;
}
.row button {
    position: relative; /* above the area of the link */
}
.row-verdict {
    display: flex;
    flex-wrap: wrap;
    gap: 0 0.625rem;
}
</style>
