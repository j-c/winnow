<script setup lang="ts">
import type { ItemSummary } from '../api/types'
import { layout } from '../layout/layout'
import { clock, nameOf } from '../text/format'
import VideoPicture from './VideoPicture.vue'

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
        <VideoPicture v-if="layout === 'phone'" :item="item" />
    </header>
</template>

<style>
.gist-head {
    display: grid;
    gap: 0.5rem;
}
.gist-head .picture {
    margin-top: 0.5rem;
}
</style>
