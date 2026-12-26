<script setup lang="ts">
import { ref } from 'vue'
import { clearRating, raterOf, suggestAgain } from '../api/items'
import type { Gist } from '../api/types'
import NotSaved from '../parts/NotSaved.vue'
import RatingButtons from '../parts/RatingButtons.vue'
import Saving from '../parts/Saving.vue'
import VerdictWord from '../parts/VerdictWord.vue'
import { useTask } from '../state/task'
import { verdictWord } from '../text/format'

/** The verdict that counts, the owner's or else Winnow's, and whom the video is for. Why, and another verdict, open on request. */
const props = defineProps<{ itemId: string; gist: Gist }>()
const asking = useTask(() => suggestAgain(props.itemId))
const rater = raterOf(props.itemId)

const isOpen = ref(false)
</script>

<template>
    <section class="suggestion" aria-label="Suggestion">
        <div class="suggestion-line">
            <p>
                <VerdictWord v-if="gist.rating" whose="You" :verdict="gist.rating.verdict" pill-only />
                <template v-else-if="gist.suggestion">
                    <VerdictWord whose="Suggestion" :verdict="gist.suggestion.verdict" pill-only />
                    <span v-if="gist.suggestion.closeCall" class="muted">Close call</span>
                </template>
                <span v-else class="muted">No verdict yet</span>
            </p>
            <Saving :rater="rater" />
            <button
                class="quiet suggestion-toggle"
                type="button"
                :aria-expanded="isOpen"
                :aria-label="gist.rating || gist.suggestion ? 'Why, or change the verdict' : 'Choose a verdict'"
                @click="isOpen = !isOpen"
            >
                <svg aria-hidden="true" viewBox="0 0 16 16" width="18" height="18"><path d="M3 6l5 5 5-5" /></svg>
            </button>
        </div>
        <p v-if="gist.suggestionState === 'pending'" class="note">Making a new suggestion…</p>
        <div v-else-if="gist.suggestionState === 'failed'" class="note failed stack">
            <p>Winnow could not make a {{ gist.suggestion ? 'new suggestion' : 'suggestion' }}.</p>
            <button type="button" :aria-disabled="asking.busy" @click="asking.run()">Try again</button>
            <p v-if="asking.problem" class="error" role="alert">{{ asking.problem.message }}</p>
        </div>
        <p class="muted">Best for: {{ gist.audience }}</p>
        <template v-if="isOpen">
            <p v-if="gist.suggestion">
                <!-- The reason is Winnow's, and the pill above it may say something else. -->
                <template v-if="gist.rating && gist.rating.verdict !== gist.suggestion.verdict"
                    >Winnow suggests {{ verdictWord(gist.suggestion.verdict) }}: </template
                >{{ gist.suggestion.reason }}
            </p>
            <RatingButtons
                :rater="rater"
                :rating="gist.rating ?? null"
                :suggestion="gist.suggestion ?? null"
                :clear="() => clearRating(itemId)"
            />
        </template>
        <!-- Also while the rating is closed: opening the video marks it as watched, and that can fail too. -->
        <NotSaved :rater="rater" />
    </section>
</template>

<style>
.suggestion {
    display: grid;
    gap: 0.5rem;
    padding: 0.375rem 1rem 0.75rem;
    border: 1px solid var(--wn-line);
    border-radius: 1rem;
    background: var(--wn-surface);
}
.suggestion-line {
    position: relative;
    display: flex;
    align-items: center;
}
.suggestion-line > p {
    display: flex;
    flex: 1;
    flex-wrap: wrap;
    align-items: center;
    column-gap: 0.75rem;
}
.suggestion-toggle {
    flex: none;
    margin-right: -0.8125rem; /* the chevron stands where the text ends */
}
/* The whole line opens it, and what it says about saving moves nothing. */
.suggestion-toggle::after {
    position: absolute;
    inset: 0;
    content: '';
}
.suggestion-toggle svg {
    fill: none;
    stroke: currentColor;
    stroke-width: 1.75;
    transition: transform 0.15s;
}
.suggestion-toggle[aria-expanded='true'] svg {
    transform: rotate(180deg);
}
</style>
