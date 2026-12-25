<script setup lang="ts">
import { computed, nextTick, onUnmounted, useTemplateRef } from 'vue'
import { raterOf } from '../api/items'
import type { Rating, Suggestion, Verdict } from '../api/types'
import DraftField from '../parts/DraftField.vue'
import { createDraft } from '../state/drafts'
import { reasons, reasonWords, verdicts, verdictWord } from '../text/format'

/**
 * The owner's rating. Each tap is saved at once, and the buttons show what is saved. Words are saved with their own button, and stay in
 * the field until then, whatever else happens (FR-025).
 */
const props = defineProps<{ itemId: string; suggestion: Suggestion | null; rating: Rating | null }>()
const rater = raterOf(props.itemId)

const words = createDraft({
    of: props.itemId,
    saved: () => props.rating?.words ?? '',
    send: (text: string) => rater.saveWords(text),
})
onUnmounted(() => words.discard())
const hasWords = computed(() => props.rating !== null || (words.state !== 'none' && words.state !== 'saved'))

/** Agreeing comes first, because it is what one does most. */
const choices = computed(() => {
    const suggested = props.suggestion?.verdict
    if (props.rating !== null || suggested === undefined) {
        return verdicts.map((verdict) => ({ verdict, words: verdictWord(verdict) }))
    }
    const others = verdicts.filter((verdict) => verdict !== suggested)
    return [
        { verdict: suggested, words: 'Agree' },
        ...others.map((verdict) => ({ verdict, words: `Should be ${verdictWord(verdict)}` })),
    ]
})

const group = useTemplateRef('group')
async function choose(verdict: Verdict) {
    await rater.change({ verdict, suggestionId: props.suggestion?.id })
    // The buttons may have changed places, and one that moves loses the focus.
    await nextTick()
    if (document.activeElement === document.body) {
        group.value?.querySelector<HTMLElement>(`[data-verdict="${verdict}"]`)?.focus()
    }
}
</script>

<template>
    <div class="rating">
        <div ref="group" class="actions" role="group" aria-label="Your verdict">
            <button
                v-for="choice in choices"
                :key="choice.verdict"
                type="button"
                :data-verdict="choice.verdict"
                :aria-pressed="rating ? rating.verdict === choice.verdict : undefined"
                @click="choose(choice.verdict)"
            >
                {{ choice.words }}
            </button>
        </div>
        <template v-if="rating">
            <fieldset>
                <legend class="small">Why? <span class="muted">(if you like)</span></legend>
                <div class="actions">
                    <button
                        v-for="reason in reasons"
                        :key="reason"
                        class="small"
                        type="button"
                        :aria-pressed="rating.reasons.includes(reason)"
                        @click="rater.reason(reason, !rating.reasons.includes(reason))"
                    >
                        {{ reasonWords(reason) }}
                    </button>
                </div>
            </fieldset>
        </template>
        <DraftField v-if="hasWords" label="In your own words" :draft="words" :max-length="500" :rows="2" />
        <div class="actions">
            <template v-if="rating">
                <button
                    class="small"
                    type="button"
                    :aria-pressed="rating.watched"
                    @click="rater.watched(!rating.watched)"
                >
                    I watched it
                </button>
                <button class="quiet small" type="button" @click="rater.remove()">Remove my rating</button>
            </template>
            <span class="muted small" role="status">{{ rater.saving ? 'Saving…' : '' }}</span>
        </div>
        <div v-if="rater.failed" class="actions" role="alert">
            <span class="error">Not saved. {{ rater.failed.message }}</span>
            <button type="button" @click="rater.again()">Try again</button>
        </div>
    </div>
</template>

<style>
.rating {
    display: grid;
    gap: 0.75rem;
}
.rating legend {
    margin-bottom: 0.375rem;
    font-weight: 600;
}
</style>
