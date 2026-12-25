<script lang="ts">
import { ref } from 'vue'
import type { Router } from 'vue-router'
import { submit } from '../api/items'
import { useTask } from '../state/task'

// The field stands in the library or in the bar. What is typed in one is in the other after a change of the layout.
const link = ref('')
const adding = useTask(async (url: string, router: Router) => {
    const before = router.currentRoute.value.path
    const { duplicate, item } = await submit(url)
    // One that is already there opens, unless the owner has gone elsewhere meanwhile.
    if (duplicate && router.currentRoute.value.path === before) {
        await router.push(`/items/${item.id}`)
        if (router.currentRoute.value.params['id'] !== item.id) return // the owner stays with what is not saved
    }
    if (link.value === url) link.value = ''
})
</script>

<script setup lang="ts">
import { useId, watch } from 'vue'
import { useRouter } from 'vue-router'

/** Submits a video. What was typed stays until Winnow has taken it. */
defineProps<{ inBar?: boolean }>()
const router = useRouter()
const id = useId()
watch(link, () => (adding.problem = null))
</script>

<template>
    <form class="add" :class="{ 'in-bar': inBar }" @submit.prevent="adding.run(link, router)">
        <label :for="id" :class="{ 'visually-hidden': inBar }">Paste a YouTube link</label>
        <input
            :id="id"
            v-model="link"
            type="text"
            inputmode="url"
            autocomplete="off"
            autocapitalize="off"
            spellcheck="false"
            :placeholder="inBar ? 'Paste a YouTube link' : 'www.youtube.com/watch?v=…'"
            required
            :aria-invalid="adding.problem !== null"
            :aria-describedby="adding.problem ? `${id}-problem` : undefined"
        />
        <button class="primary" type="submit" :aria-disabled="adding.busy">Add</button>
        <p v-if="adding.problem" :id="`${id}-problem`" class="add-problem error" role="alert">
            {{ adding.problem.message }}
        </p>
    </form>
</template>

<style>
.add {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    gap: 0.5rem;
}
.add:not(.in-bar) > :is(label, .add-problem) {
    grid-column: 1 / -1;
}
.add.in-bar {
    position: relative;
    flex: 1;
    max-width: 40rem;
}
.in-bar .add-problem {
    position: absolute;
    top: calc(100% + 0.25rem);
    left: 0;
    padding: 0.5rem 0.75rem;
    border: 1px solid var(--wn-danger);
    border-radius: var(--radius);
    background: var(--wn-surface);
}
</style>
