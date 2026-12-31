<script setup lang="ts">
import { computed, ref, useTemplateRef, watch } from 'vue'
import { reprocess, retry, suggestAgain } from '../api/items'
import type { Gist, ItemSummary } from '../api/types'
import Menu, { type MenuEntry } from '../parts/Menu.vue'
import { useTask } from '../state/task'
import { clock, nameOf } from '../text/format'
import DeleteQuestion from './DeleteQuestion.vue'

/**
 * What it is: title, who made it, how long it is. At the end of that line is the menu with what one can do with the whole gist, and under it
 * what became of that. The gist is null while there is none.
 */
const props = defineProps<{ item: ItemSummary; gist: Gist | null }>()
const menu = useTemplateRef('menu')
const again = useTemplateRef('again')
const asking = useTask((ask: (id: string) => Promise<unknown>) => ask(props.item.id))
const isDeleting = ref(false)
const isReprocessed = computed(() => props.gist?.reprocessState === 'pending')

const entries = computed(() => {
    const all: MenuEntry[] = []
    if (props.gist) {
        const { suggestion, suggestionState } = props.gist
        // One that failed has "Try again" where it is missing. A gist that is reprocessed gets a new one anyway (003 FR-017).
        if (suggestion && suggestionState !== 'failed') {
            const isBlocked = asking.busy || suggestionState === 'pending' || isReprocessed.value
            all.push({ name: 'Suggest again', run: () => asking.run(suggestAgain), isBlocked })
        }
        // It does not ask first: the old gist stays until the new one is there (005 FR-019).
        const isBlocked = asking.busy || isReprocessed.value
        all.push({ name: 'Reprocess', run: () => asking.run(reprocess), isBlocked })
    } else if (props.item.status === 'failed') {
        // Also where "Retry" is not offered: what stood in the way can be gone, for example with a newer Winnow.
        all.push({ name: 'Reprocess', run: () => asking.run(retry), isBlocked: asking.busy })
    }
    all.push({ name: 'Delete', run: () => (isDeleting.value = true), isDanger: true })
    return all
})

// "Try again" goes away with its message, and a quick answer skips the time in between. The focus goes to the menu before that, which has the same.
const hasFailed = computed(() => props.gist?.reprocessState === 'failed')
watch(hasFailed, () => {
    if (again.value && document.activeElement === again.value) menu.value?.focus()
})
</script>

<template>
    <header class="gist-head">
        <h1 tabindex="-1">{{ nameOf(item.video) }}</h1>
        <div class="gist-by">
            <p v-if="item.video.channelName" class="muted">
                <a
                    v-if="item.video.channelUrl"
                    :href="item.video.channelUrl"
                    target="_blank"
                    rel="noopener noreferrer"
                    >{{ item.video.channelName }}</a><template v-else>{{ item.video.channelName }}</template
                >{{ item.video.durationSeconds ? ` · ${clock(item.video.durationSeconds)}` : '' }}
            </p>
            <Menu ref="menu" name="More actions" :entries="entries" />
        </div>
        <p v-if="isReprocessed" class="note">Making this gist again… You can go on reading this one.</p>
        <div v-else-if="hasFailed" class="note failed stack">
            <p>This gist could not be made again. {{ gist?.reprocessFailure?.message }}</p>
            <button ref="again" type="button" :aria-disabled="asking.busy" @click="asking.run(reprocess)">
                Try again
            </button>
        </div>
        <p v-if="asking.problem" class="error" role="alert">Not started. {{ asking.problem.message }}</p>
        <DeleteQuestion v-if="isDeleting" :item="item" @close="isDeleting = false" />
    </header>
</template>

<style>
.gist-head {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.5rem;
}
.gist-by {
    display: flex;
    gap: 0.75rem;
    align-items: flex-start;
    min-height: 1.5rem;
}
.gist-by > p {
    flex: 1;
    min-width: 0;
}
/* The button is larger than its line. It reaches into the space around it, with the dots where the text ends. */
.gist-by > .menu {
    margin: -0.625rem -0.8125rem -0.625rem auto;
}
</style>
