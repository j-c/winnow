<script setup lang="ts">
import type { Verdict } from '../api/types'
import { verdictWord } from '../text/format'

/** A verdict with whose it is: Winnow only suggests (001 FR-012b). */
defineProps<{ whose: 'You' | 'Suggestion'; verdict: Verdict }>()
</script>

<template>
    <span class="verdict"
        >{{ whose }}: <strong :class="['pill', `pill-${verdict}`]">{{ verdictWord(verdict) }}</strong></span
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
