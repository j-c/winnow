<script setup lang="ts">
import type { ItemSummary } from '../api/types'
import { clock, nameOf } from '../text/format'

/** What it is: title, who made it, how long it is. */
defineProps<{ item: ItemSummary }>()
</script>

<template>
    <header class="gist-head">
        <h1 tabindex="-1">{{ nameOf(item.video) }}</h1>
        <p v-if="item.video.channelName" class="muted">
            <a v-if="item.video.channelUrl" :href="item.video.channelUrl" target="_blank" rel="noopener noreferrer">{{
                item.video.channelName
            }}</a><template v-else>{{ item.video.channelName }}</template
            >{{ item.video.durationSeconds ? ` · ${clock(item.video.durationSeconds)}` : '' }}
        </p>
    </header>
</template>

<style>
.gist-head {
    display: grid;
    gap: 0.5rem;
}
</style>
