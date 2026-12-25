<script setup lang="ts">
import { useTemplateRef, watch } from 'vue'
import { useLibrary } from '../api/queries'
import type { Status } from '../api/types'
import { announce } from '../layout/announce'
import { layout } from '../layout/layout'
import { keepPlace } from '../layout/place'
import Failed from '../parts/Failed.vue'
import Loading from '../parts/Loading.vue'
import { nameOf, statusWords } from '../text/format'
import LibraryRow from './LibraryRow.vue'
import NothingYet from './NothingYet.vue'
import { followWithOlder } from './older'

/** The whole library, newest first: a page on a phone, a column or a dialog elsewhere. */
const props = defineProps<{ openId?: string | undefined }>()
const library = useLibrary()
const { rows, data, error, refetch, isFetchingNextPage, isFetchNextPageError, fetchNextPage } = library

keepPlace(useTemplateRef('root'), '.row')
followWithOlder(useTemplateRef('end'), library)

// What becomes of a video is said, wherever one is in the library. The open gist says all of its steps itself.
const statuses = new Map<string, Status>()
watch(
    rows,
    (now) => {
        for (const { id, status, video } of now) {
            const before = statuses.get(id)
            statuses.set(id, status)
            const isOver = status === 'done' || status === 'failed'
            if (before && before !== status && isOver && id !== props.openId) {
                announce(`${nameOf(video)}: ${statusWords(status)}`)
            }
        }
    },
    { immediate: true },
)
</script>

<template>
    <div ref="root" class="library-list">
        <Failed v-if="!data && error" what="The library could not be loaded." :problem="error" @again="refetch()" />
        <Loading v-else-if="!data" />
        <NothingYet v-else-if="rows.length === 0 && layout === 'phone'" />
        <ul aria-label="Your videos">
            <LibraryRow v-for="item in rows" :key="item.id" :item="item" :open="item.id === openId" />
        </ul>
        <Failed
            v-if="isFetchNextPageError"
            what="Older gists could not be loaded."
            :problem="error"
            @again="fetchNextPage()"
        />
        <Loading v-else-if="isFetchingNextPage" />
        <div ref="end" class="library-end" aria-hidden="true"></div>
    </div>
</template>

<style>
.library-list {
    position: relative;
}
.library-list > :is(.loading, .nothing-yet) {
    padding: 0.75rem 1rem;
}
.library-end {
    position: absolute;
    bottom: 0;
    width: 1px;
    height: min(100%, 100vh);
    pointer-events: none;
}
</style>
