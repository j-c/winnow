<script lang="ts">
import { computed, watch } from 'vue'
import type { Router } from 'vue-router'
import { submit } from '../api/items'
import { useTask } from '../state/task'
import { link, message } from './arrived'
import { search } from './search'

const adding = useTask(async (url: string, router: Router) => {
    message.value = null
    const before = router.currentRoute.value.path
    const { duplicate, item } = await submit(url)
    if (!duplicate) search.end() // the new one is on top of the library, and would fit no search yet
    // One that is already there opens, unless the owner has gone elsewhere meanwhile.
    if (duplicate && router.currentRoute.value.path === before) {
        await router.push(`/items/${item.id}`)
        if (router.currentRoute.value.params['id'] !== item.id) return // the owner stays with what is not saved
    }
    if (link.value === url) link.value = ''
})
watch(link, () => (adding.problem = null))

/** One of the two at most: a message is about what arrived, and goes as soon as the owner submits it. */
const said = computed(() =>
    adding.problem ? { words: adding.problem.message, kind: 'problem' as const } : message.value,
)
</script>

<script setup lang="ts">
import { useId } from 'vue'
import { useRouter } from 'vue-router'

/** Submits a video, in one field with its button. What was typed stays until Winnow has taken it. */
defineProps<{ inBar?: boolean }>()
const router = useRouter()
const id = useId()
</script>

<template>
    <form class="add" :class="{ 'in-bar': inBar }" @submit.prevent="adding.run(link, router)">
        <label :for="id" :class="{ 'visually-hidden': inBar }">Paste a YouTube link</label>
        <div class="add-field">
            <input
                :id="id"
                v-model="link"
                type="text"
                inputmode="url"
                autocomplete="off"
                autocapitalize="off"
                spellcheck="false"
                :placeholder="inBar ? 'Paste a YouTube link' : 'youtu.be/…'"
                required
                :aria-invalid="said?.kind === 'problem'"
                :aria-describedby="said ? `${id}-said` : undefined"
            />
            <!-- A link of any kind goes in at the left, and the few lines of its gist come out at the right. -->
            <svg class="add-icon" aria-hidden="true" viewBox="0 0 16 16" width="20" height="20">
                <path
                    transform="rotate(-45 8 8)"
                    d="M6.75 5H4.5a3 3 0 0 0 0 6h2.25M9.25 5h2.25a3 3 0 0 1 0 6H9.25M5.5 8h5"
                />
            </svg>
            <button class="primary" type="submit" :aria-disabled="adding.busy">
                <svg aria-hidden="true" viewBox="0 0 16 16" width="16" height="16">
                    <path class="lines" d="M2 4.25h5M2 8.25h7M2 12.25h11" />
                    <path
                        d="M12 .75c.4 2.3 1.2 3.1 3.5 3.5-2.3.4-3.1 1.2-3.5 3.5-.4-2.3-1.2-3.1-3.5-3.5 2.3-.4 3.1-1.2 3.5-3.5z"
                    />
                </svg>
                Get gist
            </button>
        </div>
        <p v-if="said?.kind === 'problem'" :id="`${id}-said`" class="add-said error" role="alert">{{ said.words }}</p>
        <p v-else-if="said" :id="`${id}-said`" class="add-said">{{ said.words }}</p>
    </form>
</template>

<style>
.add {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.5rem;
}
.add.in-bar {
    position: relative;
}

/* The input is the whole field, and the picture and the button lie in it. So its edge and its ring are those of all three. */
.add-field {
    --button: 6.75rem;
    position: relative;
}
.add-field input {
    padding-inline: 2.625rem calc(var(--button) + 0.25rem);
    text-overflow: ellipsis;
}
.add-icon {
    position: absolute;
    top: calc(50% - 10px);
    left: 0.75rem;
    fill: none;
    stroke: var(--wn-text-muted);
    stroke-width: 1.3;
    stroke-linecap: round;
    pointer-events: none;
}
.add-field button {
    position: absolute;
    top: 0;
    right: 0;
    width: var(--button);
    height: 100%;
    padding: 0;
    border: 5px solid transparent; /* belongs to the button, so that it is large enough to be touched */
    background-clip: padding-box;
    font-size: 0.9375rem;
    font-weight: 600;
    white-space: nowrap;
}
.add-field button svg {
    fill: currentColor;
}
.add-field .lines {
    stroke: currentColor;
    stroke-width: 1.6;
    stroke-linecap: round;
}
.in-bar .add-said {
    position: absolute;
    top: calc(100% + 0.25rem);
    left: 0;
    padding: 0.5rem 0.75rem;
    border: 1px solid var(--wn-field-line);
    border-radius: var(--radius);
    background: var(--wn-surface);
}
/* The field is in the middle of the window, and beside a gist's place the list ends there at the latest. The new video is at its top. */
.in-bar .add-said:not(.error) {
    left: 50%;
    width: max-content;
    max-width: calc(50vw - 1rem);
}
.in-bar .add-said.error {
    border-color: var(--wn-danger);
}
</style>
