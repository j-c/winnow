<script setup lang="ts">
import type { CheckCount, CheckOutcome } from '../api/types'
import Fold from '../parts/Fold.vue'
import VerdictWord from '../parts/VerdictWord.vue'
import { count, moment, number, verdicts, verdictWord } from '../text/format'

/** What came out of the last check that went through (003 FR-032 and FR-033). */
defineProps<{ title: string; result: CheckOutcome }>()
const outOf = ({ agreed, of }: CheckCount) => (of === 0 ? '–' : `${agreed} of ${of}`)
const enough = 10
</script>

<template>
    <section class="stack">
        <h2>{{ title }}</h2>
        <p class="muted small">
            From {{ moment(result.finishedAt) }}.
            <template v-if="result.tasteChangedSince">Your description has changed since.</template>
        </p>
        <p v-if="result.tooFew" class="note">
            Too few ratings to conclude anything. From {{ enough }} on, the numbers start to mean something.
        </p>
        <table class="counts">
            <caption>
                How often the suggestion is what you said
            </caption>
            <thead>
                <tr>
                    <th scope="col">Your verdict</th>
                    <th scope="col">Default taste</th>
                    <th scope="col">Your taste</th>
                </tr>
            </thead>
            <tbody>
                <tr class="total">
                    <th scope="row">All</th>
                    <td>{{ outOf(result.default) }}</td>
                    <td>{{ outOf(result.current) }}</td>
                </tr>
                <tr v-for="verdict in verdicts" :key="verdict">
                    <th scope="row">{{ verdictWord(verdict) }}</th>
                    <td>{{ outOf(result.default.byVerdict[verdict]) }}</td>
                    <td>{{ outOf(result.current.byVerdict[verdict]) }}</td>
                </tr>
                <tr>
                    <th scope="row">Marked as watched</th>
                    <td>{{ outOf({ agreed: result.default.watchedAgreed, of: result.default.watchedOf }) }}</td>
                    <td>{{ outOf({ agreed: result.current.watchedAgreed, of: result.current.watchedOf }) }}</td>
                </tr>
            </tbody>
        </table>
        <p v-if="result.wrongSkips > 0">
            With your taste, {{ count(result.wrongSkips, 'gist') }} would be a Skip against your word.
            {{ result.wrongSkipsMarkedClose }} of them would have been marked as a close call.
        </p>
        <p v-if="result.failed > 0">
            {{ count(result.failed, 'gist') }} could not be judged and {{ result.failed === 1 ? 'is' : 'are' }} not
            counted.
        </p>
        <template v-if="result.differences.length > 0">
            <h3>Where your taste still differs from what you said</h3>
            <ul class="differences">
                <li v-for="difference in result.differences" :key="difference.ratingId">
                    <p>
                        <RouterLink
                            class="rated-title"
                            :to="
                                difference.itemId
                                    ? `/items/${difference.itemId}`
                                    : `/taste/ratings/${difference.ratingId}`
                            "
                            >{{ difference.title ?? difference.videoUrl }}</RouterLink
                        >
                        <span v-if="!difference.itemId" class="muted small"> · gist deleted</span>
                    </p>
                    <p class="actions small">
                        <VerdictWord whose="You" :verdict="difference.ownersVerdict" />
                        <VerdictWord whose="Suggestion" :verdict="difference.verdict" />
                        <span v-if="difference.closeCall" class="muted">Close call</span>
                    </p>
                </li>
            </ul>
        </template>
        <Fold title="Details" :level="3">
            <p class="small">
                Judged by {{ result.model }} ({{ result.provider }}), with {{ number(result.inputTokens) }} tokens read
                and {{ number(result.outputTokens) }} written.
            </p>
        </Fold>
    </section>
</template>

<style>
.counts {
    width: 100%;
    border-collapse: collapse;
}
.counts caption {
    padding-bottom: 0.5rem;
    font-weight: 600;
    text-align: left;
}
.counts :is(th, td) {
    padding: 0.5rem 0.5rem 0.5rem 0;
    border-bottom: 1px solid var(--wn-line);
    font-weight: 400;
    text-align: left;
}
.counts thead th {
    color: var(--wn-text-muted);
    font-size: 0.875rem;
}
.counts .total :is(th, td) {
    font-weight: 600;
}
.differences li {
    display: grid;
    gap: 0.25rem;
    padding: 0.75rem 0;
    border-top: 1px solid var(--wn-line);
}
</style>
