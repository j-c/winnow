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
import Tags from './Tags.vue'

/**
 * The verdict that counts, the owner's or else Winnow's, and the tags, in one line under the title. Whom the video is for, why, and another
 * verdict open on request (specs/005-gist-tags/contracts/ui.md).
 */
const props = defineProps<{ itemId: string; gist: Gist }>()
const asking = useTask(() => suggestAgain(props.itemId))
const rater = raterOf(props.itemId)

const isOpen = ref(false)
</script>

<template>
    <section class="suggestion" aria-label="Suggestion">
        <div class="suggestion-line">
            <div class="suggestion-words">
                <VerdictWord
                    v-if="gist.rating"
                    whose="You"
                    :verdict="gist.rating.verdict"
                    :suggested="gist.suggestion?.verdict"
                    pill-only
                />
                <template v-else-if="gist.suggestion">
                    <VerdictWord whose="Suggestion" :verdict="gist.suggestion.verdict" pill-only />
                    <span v-if="gist.suggestion.closeCall" class="muted">Close call</span>
                </template>
                <span v-else class="muted">No verdict yet</span>
                <Tags v-if="gist.tags.length > 0" :tags="gist.tags" :all="isOpen" />
            </div>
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
            <button
                type="button"
                :aria-disabled="asking.busy || gist.reprocessState === 'pending'"
                @click="gist.reprocessState !== 'pending' && asking.run()"
            >
                Try again
            </button>
            <p v-if="asking.problem" class="error" role="alert">{{ asking.problem.message }}</p>
        </div>
        <template v-if="isOpen">
            <p class="muted">Best for: {{ gist.audience }}</p>
            <p v-if="gist.suggestion">
                <!-- The reason is Winnow's, and the pill above it may say something else. -->
                <template v-if="gist.rating && gist.rating.verdict !== gist.suggestion.verdict"
                    >Winnow suggests {{ verdictWord(gist.suggestion.verdict) }}: </template
                >{{ gist.suggestion.reason }}
            </p>
            <div class="your-verdict">
                <h2 class="small">Your verdict</h2>
                <Saving :rater="rater" />
            </div>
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
    grid-template-columns: minmax(0, 1fr); /* a long tag is cut, and does not make the page wider */
    gap: 0.5rem;
    padding: 0.375rem 1rem;
    border: 1px solid var(--wn-line);
    border-radius: 1rem;
    background: var(--wn-surface);
}
.suggestion > :last-child:not(.suggestion-line) {
    margin-bottom: 0.625rem;
}
.suggestion-line {
    position: relative;
    display: flex;
    align-items: flex-start;
}
/* The first row is as high as the chevron. */
.suggestion-words {
    display: flex;
    flex: 1;
    flex-wrap: wrap;
    align-items: center;
    gap: 0.375rem;
    min-width: 0;
    padding: 0.5625rem 0;
}
.suggestion-words .verdict,
.suggestion-words .muted:not(li) {
    margin-right: 0.25rem;
}
/* Not a line of text, which would hold the pill higher than the tags beside it. */
.suggestion-words .verdict {
    display: flex;
}
/* Every verdict is as wide as the widest with a sign, so that another one moves no tag, and neither does the owner's own. */
.suggestion-words .pill {
    padding: 0 0.5rem;
    text-align: center;
}
.suggestion-words .pill::after {
    display: block;
    height: 0;
    padding-right: 1rem; /* the sign and the space before it */
    overflow: hidden;
    visibility: hidden;
    content: 'Watch';
}
/* "Close call" goes away with a rating, so the tags move there anyway, and a narrow line needs the room. */
.suggestion-words .verdict:has(+ .muted) .pill::after {
    padding-right: 0;
}
.suggestion-toggle {
    flex: none;
    margin-right: -0.8125rem; /* the chevron stands where the text ends */
}
/* The whole line opens it, also a tag. */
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
/* What it says about saving stands beside the heading, and moves nothing. */
.your-verdict {
    display: flex;
    align-items: center;
    gap: 0.75rem;
    min-height: 1.5rem;
}
</style>
