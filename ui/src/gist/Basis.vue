<script setup lang="ts">
import { suggestAgain } from '../api/items'
import type { Gist, Suggestion } from '../api/types'
import Fold from '../parts/Fold.vue'
import { useTask } from '../state/task'
import { count, verdictWord } from '../text/format'

/** What the suggestion was based on (003 FR-021), with another try beside it. A gist that is reprocessed gets a new one anyway. */
const props = defineProps<{
    itemId: string
    suggestion: Suggestion
    state: Gist['suggestionState']
    isReprocessing: boolean
}>()
const asking = useTask(() => suggestAgain(props.itemId))
</script>

<template>
    <div class="basis">
        <Fold title="What this suggestion was based on">
            <p v-if="!suggestion.withAdditions">
                It was made together with the gist, before Winnow looked at anybody's taste.
            </p>
            <template v-else>
                <p>
                    The gist, what watching adds, and the description of what is worth your time{{
                        suggestion.tasteChangedSince ? ', which has changed since' : ''
                    }}.
                </p>
                <template v-if="suggestion.ratingsConsidered.length > 0">
                    <p>Your ratings that were considered:</p>
                    <ul class="considered">
                        <li v-for="rated in suggestion.ratingsConsidered" :key="rated.id">
                            {{ verdictWord(rated.verdict) }}:
                            <RouterLink v-if="rated.itemId" :to="`/items/${rated.itemId}`">{{
                                rated.title ?? 'A gist without a title'
                            }}</RouterLink>
                            <template v-else>{{ rated.title ?? 'A gist without a title' }} (deleted)</template>
                        </li>
                    </ul>
                </template>
                <p v-else-if="suggestion.ratingsRemovedSince === 0">There were no ratings of yours yet.</p>
                <p v-if="suggestion.ratingsRemovedSince > 0">
                    {{ count(suggestion.ratingsRemovedSince, 'more rating') }} that you have removed since.
                </p>
            </template>
            <p class="muted small">Suggested by {{ suggestion.model }} ({{ suggestion.provider }}).</p>
        </Fold>
        <div v-if="state !== 'failed'" class="actions">
            <button
                type="button"
                :aria-disabled="asking.busy || state === 'pending' || isReprocessing"
                @click="state === 'ready' && !isReprocessing && asking.run()"
            >
                Suggest again
            </button>
            <span v-if="asking.problem" class="error" role="alert">{{ asking.problem.message }}</span>
        </div>
    </div>
</template>

<style>
.basis {
    display: grid;
    gap: 0.5rem;
}
.considered li {
    padding: 0.25rem 0;
}
</style>
