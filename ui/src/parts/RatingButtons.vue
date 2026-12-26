<script setup lang="ts">
import { computed, nextTick, useId, useTemplateRef } from 'vue'
import type { Rating, Suggestion } from '../api/types'
import type { Rater } from '../state/rating'
import { reasons, reasonWords, verdicts, verdictWord } from '../text/format'

/** The owner's verdict and why. Each tap is saved at once, and the buttons show what is saved (FR-025). */
const props = defineProps<{
    rater: Rater
    rating: Rating | null
    suggestion?: Suggestion | null
    /** Takes the rating back. Left out where that is asked about first. */
    clear?: () => Promise<void>
}>()
const hint = useId()

/** What Winnow suggests is selected until the owner chooses. Choosing the same is to agree, and Winnow learns from that as well. */
const selected = computed(() => props.rating?.verdict ?? props.suggestion?.verdict)

const group = useTemplateRef('group')
async function clearAll() {
    await props.clear!()
    // The button is gone when that went through, and the focus with it.
    await nextTick()
    if (document.activeElement === document.body) {
        const buttons = group.value
        const next = buttons?.querySelector<HTMLElement>('[aria-pressed=true]') ?? buttons?.querySelector('button')
        next?.focus()
    }
}
</script>

<template>
    <div class="rating">
        <div class="actions">
            <div
                ref="group"
                class="actions"
                role="group"
                aria-label="Verdict"
                :aria-describedby="!rating && suggestion ? hint : undefined"
            >
                <button
                    v-for="verdict in verdicts"
                    :key="verdict"
                    type="button"
                    :aria-pressed="selected === verdict"
                    @click="rater.change({ verdict, suggestionId: suggestion?.id })"
                >
                    {{ verdictWord(verdict) }}
                </button>
            </div>
            <button v-if="rating && clear" class="quiet small" type="button" @click="clearAll">
                Clear{{ suggestion ? ` (back to ${verdictWord(suggestion.verdict)})` : '' }}
            </button>
        </div>
        <p v-if="!rating && suggestion" :id="hint" class="muted small">
            Selected by Winnow. Press it if you agree, or choose another.
        </p>
        <fieldset v-if="rating">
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
    </div>
</template>

<style>
.rating {
    display: grid;
    gap: 0.75rem;
}
.rating > .actions {
    column-gap: 1rem;
}
.rating > .actions > button {
    padding-inline: 0; /* on a phone it stands in a line of its own, and begins where the others do */
}
.rating legend {
    margin-bottom: 0.375rem;
    font-weight: 600;
}
</style>
