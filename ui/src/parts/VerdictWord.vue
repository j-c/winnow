<script setup lang="ts">
import { computed } from 'vue'
import type { Verdict } from '../api/types'
import { verdictWord } from '../text/format'

/**
 * A verdict with whose it is: Winnow only suggests (001 FR-012b). Where the pill stands alone, only screen readers are told so in words, and
 * the owner's own has a sign in it: a check mark where Winnow suggests the same, or else a pencil.
 * @param suggested What Winnow suggests now, for that sign. Nothing without a suggestion.
 */
const props = defineProps<{
    whose: 'You' | 'Suggestion'
    verdict: Verdict
    pillOnly?: boolean
    suggested?: Verdict | null | undefined
}>()
const hasSign = computed(() => props.pillOnly && props.whose === 'You')
const isAgreed = computed(() => props.verdict === props.suggested)
</script>

<template>
    <span class="verdict"
        ><span :class="{ 'visually-hidden': pillOnly }">{{ whose }}: </span
        ><strong :class="['pill', `pill-${verdict}`]"
            >{{ verdictWord(verdict)
            }}<svg
                v-if="hasSign"
                class="sign"
                :class="isAgreed ? 'agreed' : 'edited'"
                aria-hidden="true"
                viewBox="0 0 12 12"
                width="12"
                height="12"
            >
                <path
                    :d="isAgreed ? 'M1.75 6.5l3 3L10.5 3' : 'M1.5 10.5l.7-2.9L8.3 1.5l2.2 2.2L4.4 9.8zM6.9 2.9l2.2 2.2'"
                /></svg></strong
        ><span v-if="hasSign && suggested" class="visually-hidden">{{
            isAgreed ? ', as suggested' : `, ${verdictWord(suggested)} was suggested`
        }}</span></span
    >
</template>

<style>
.verdict {
    white-space: nowrap;
}
.pill {
    display: inline-block;
    padding: 0 0.625rem;
    border: 1px solid currentColor;
    border-radius: 1rem;
    font-size: 0.875rem;
    font-weight: 600;
    line-height: 1.5rem;
}
.pill .sign {
    margin-left: 0.25rem;
    fill: none;
    stroke: currentColor;
    stroke-width: 1.25;
    stroke-linejoin: round;
    vertical-align: -0.0625rem;
}
.pill .agreed {
    stroke-width: 2;
    stroke-linecap: round;
}
.pill-watch {
    color: var(--wn-verdict-watch);
}
.pill-skim {
    color: var(--wn-verdict-skim);
}
.pill-skip {
    color: var(--wn-verdict-skip);
}
</style>
