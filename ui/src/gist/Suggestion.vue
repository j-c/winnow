<script setup lang="ts">
import { suggestAgain } from '../api/items'
import type { Gist } from '../api/types'
import VerdictWord from '../parts/VerdictWord.vue'
import { useTask } from '../state/task'
import Rating from './Rating.vue'

/** What Winnow suggests, whom the video is for, and what the owner says about it. */
const props = defineProps<{ itemId: string; gist: Gist }>()
const asking = useTask(() => suggestAgain(props.itemId))
</script>

<template>
    <section class="suggestion" aria-label="Suggestion">
        <p v-if="gist.rating || gist.suggestion" class="verdicts">
            <VerdictWord v-if="gist.rating" whose="You" :verdict="gist.rating.verdict" />
            <VerdictWord v-if="gist.suggestion" whose="Suggestion" :verdict="gist.suggestion.verdict" />
            <span v-if="gist.suggestion?.closeCall" class="muted">Close call</span>
        </p>
        <p v-if="gist.suggestion">{{ gist.suggestion.reason }}</p>
        <p v-if="gist.suggestionState === 'pending'" class="note">Making a new suggestion…</p>
        <div v-else-if="gist.suggestionState === 'failed'" class="note failed stack">
            <p>Winnow could not make a {{ gist.suggestion ? 'new suggestion' : 'suggestion' }}.</p>
            <button type="button" :aria-disabled="asking.busy" @click="asking.run()">Try again</button>
            <p v-if="asking.problem" class="error" role="alert">{{ asking.problem.message }}</p>
        </div>
        <p class="muted">Best for: {{ gist.audience }}</p>
        <Rating :item-id="itemId" :suggestion="gist.suggestion ?? null" :rating="gist.rating ?? null" />
    </section>
</template>

<style>
.suggestion {
    display: grid;
    gap: 0.75rem;
    padding: 1rem;
    border: 1px solid var(--wn-line);
    border-radius: 1rem;
    background: var(--wn-surface);
}
.verdicts {
    display: flex;
    flex-wrap: wrap;
    gap: 0.375rem 1rem;
}
</style>
