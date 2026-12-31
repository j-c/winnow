<script setup lang="ts">
import type { FoundMatch, ItemSummary } from '../api/types'
import DeleteGist from '../gist/DeleteGist.vue'
import VerdictWord from '../parts/VerdictWord.vue'
import { clock, markedParts, nameOf, statusWords } from '../text/format'
import Failure from './Failure.vue'

/** `why` is there when the row was found by something that it does not show. */
defineProps<{ item: ItemSummary; open: boolean; why?: FoundMatch | undefined }>()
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
            <p v-if="why" class="row-why small">
                {{ why.in === 'tag' ? 'Tag: ' : ''
                }}<template v-for="(part, at) in markedParts(why)" :key="at"
                    ><mark v-if="part.isMarked">{{ part.text }}</mark
                    ><template v-else>{{ part.text }}</template></template
                >
            </p>
            <!-- Deleting stands in the last line, so that the title has the whole width. -->
            <div class="row-end">
                <div v-if="item.status === 'failed'" class="row-state">
                    <p class="small">{{ statusWords(item.status) }}</p>
                    <Failure :item="item" />
                </div>
                <p v-else-if="item.status !== 'done'" class="row-state small">{{ statusWords(item.status) }}</p>
                <p v-else-if="item.ownersVerdict" class="row-state small">
                    <VerdictWord whose="You" :verdict="item.ownersVerdict" :suggested="item.verdict" pill-only />
                </p>
                <p v-else-if="item.verdict" class="row-state row-verdict small">
                    <VerdictWord whose="Suggestion" :verdict="item.verdict" pill-only />
                    <span v-if="item.closeCall" class="muted">Close call</span>
                </p>
                <DeleteGist :item="item" />
            </div>
        </div>
    </li>
</template>

<style>
.row {
    position: relative;
    display: grid;
    grid-template-columns: 96px minmax(0, 1fr);
    gap: 0.75rem;
    align-items: start;
    padding: 0.75rem 1rem;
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
.row-why {
    display: -webkit-box;
    overflow: hidden;
    overflow-wrap: anywhere;
    -webkit-box-orient: vertical;
    -webkit-line-clamp: 2;
}
.row-why mark {
    background: var(--wn-now-fill);
    color: var(--wn-on-now-fill);
    font-weight: 600; /* for whoever cannot tell the colours apart */
}
.row-end {
    display: flex;
    align-items: flex-end;
    gap: 0.5rem;
    min-height: 1.5rem;
}
.row-state {
    display: grid;
    flex: 1;
    gap: 0.25rem;
    min-width: 0;
}
/* The button is larger than its line. It reaches into the space around it, with the bin where the text ends. */
.row-end > button {
    margin: -0.625rem -0.8125rem -0.625rem auto;
}
.row-end:has(.actions) > button {
    margin-block: 0;
}
.row-verdict {
    display: flex;
    align-items: baseline;
    flex-wrap: wrap;
    gap: 0 0.625rem;
}
</style>
