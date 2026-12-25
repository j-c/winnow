<script setup lang="ts">
import { computed, onUnmounted, ref, toRef, useId, useTemplateRef } from 'vue'
import { useRouter } from 'vue-router'
import { Problem } from '../api/client'
import { correctRating, removeRating, useRating } from '../api/taste'
import type { RatingReason, Verdict } from '../api/types'
import { keepPlace } from '../layout/place'
import Ask from '../parts/Ask.vue'
import Failed from '../parts/Failed.vue'
import Loading from '../parts/Loading.vue'
import SaveButton from '../parts/SaveButton.vue'
import { createDraft } from '../state/drafts'
import { useTask } from '../state/task'
import { reasons, reasonWords, verdicts, verdictWord } from '../text/format'
import { useTitle } from '../title'

/** Corrects one rating, also when its gist was deleted. All of it is saved together (data-model.md, Draft.correction). */
type Correction = { verdict: Verdict; reasons: RatingReason[]; words: string; watched: boolean }
const props = defineProps<{ id: string }>()
const router = useRouter()
const { data: rating, error, refetch } = useRating(toRef(props, 'id'))
const isNotThere = computed(() => error.value instanceof Problem && error.value.status === 404)
useTitle(() => (isNotThere.value ? 'No such rating' : rating.value ? 'Your rating' : undefined))
keepPlace(useTemplateRef('root'), '.correction > *')

const correction = createDraft<Correction>({
    saved: () => ({
        verdict: rating.value?.verdict ?? 'watch',
        reasons: reasons.filter((reason) => rating.value?.reasons.includes(reason)),
        words: rating.value?.words ?? '',
        watched: rating.value?.watched ?? false,
    }),
    send: (value) => correctRating(props.id, value),
    same: (a, b) => JSON.stringify(a) === JSON.stringify(b),
})
onUnmounted(() => correction.discard())
const change = (part: Partial<Correction>) => (correction.value = { ...correction.value, ...part })
const withReason = (reason: RatingReason, wanted: boolean) =>
    reasons.filter((r) => (r === reason ? wanted : correction.value.reasons.includes(r)))

const words = useId()
const asking = ref(false)
const removing = useTask(async () => {
    await removeRating(props.id)
    correction.discard()
    asking.value = false
    await router.replace('/taste')
})
function ask() {
    removing.problem = null
    asking.value = true
}
</script>

<template>
    <main id="content" ref="root" class="page correction" tabindex="-1">
        <template v-if="!rating">
            <template v-if="isNotThere">
                <h1 tabindex="-1">There is no such rating</h1>
                <p>Go back to <RouterLink to="/taste">your taste</RouterLink>.</p>
            </template>
            <Failed v-else-if="error" what="This rating could not be loaded." :problem="error" @again="refetch()" />
            <Loading v-else />
        </template>
        <template v-else>
            <h1 tabindex="-1">Your rating</h1>
            <h2>
                <RouterLink v-if="rating.itemId" class="rated-title" :to="`/items/${rating.itemId}`">{{
                    rating.title ?? rating.videoUrl
                }}</RouterLink>
                <a v-else class="rated-title" :href="rating.videoUrl" target="_blank" rel="noopener noreferrer">{{
                    rating.title ?? rating.videoUrl
                }}</a>
            </h2>
            <p>{{ rating.tldr }}</p>
            <p v-if="rating.suggested" class="muted">
                Winnow had suggested: {{ verdictWord(rating.suggested.verdict) }} — {{ rating.suggested.reason }}
            </p>
            <p v-if="!rating.itemId" class="note">
                You deleted this gist and kept your rating. If you remove the rating, everything that was kept with it
                is deleted too.
            </p>
            <div class="actions" role="group" aria-label="What should it have been?">
                <button
                    v-for="verdict in verdicts"
                    :key="verdict"
                    type="button"
                    :aria-pressed="correction.value.verdict === verdict"
                    @click="change({ verdict })"
                >
                    {{ verdictWord(verdict) }}
                </button>
            </div>
            <fieldset>
                <legend class="small">Why? <span class="muted">(if you like)</span></legend>
                <div class="actions">
                    <button
                        v-for="reason in reasons"
                        :key="reason"
                        class="small"
                        type="button"
                        :aria-pressed="correction.value.reasons.includes(reason)"
                        @click="change({ reasons: withReason(reason, !correction.value.reasons.includes(reason)) })"
                    >
                        {{ reasonWords(reason) }}
                    </button>
                </div>
            </fieldset>
            <div>
                <button
                    class="small"
                    type="button"
                    :aria-pressed="correction.value.watched"
                    @click="change({ watched: !correction.value.watched })"
                >
                    I watched it
                </button>
            </div>
            <div class="draft">
                <label :for="words">In your own words</label>
                <textarea
                    :id="words"
                    :value="correction.value.words"
                    rows="3"
                    maxlength="500"
                    @input="change({ words: ($event.target as HTMLTextAreaElement).value })"
                ></textarea>
            </div>
            <SaveButton :state="correction.state" :problem="correction.problem" @save="correction.save()" />
            <div class="actions correction-end">
                <RouterLink class="button" to="/taste">Back to your taste</RouterLink>
                <button class="danger" type="button" @click="ask">Remove this rating</button>
            </div>
            <Ask v-if="asking" title="Remove this rating?" stay="Cancel" @close="asking = false">
                <p v-if="rating.itemId">Winnow forgets what you said about this gist. The gist stays.</p>
                <p v-else>Everything that was kept with it is deleted too, because its gist is deleted already.</p>
                <p v-if="removing.problem" class="error" role="alert">Not removed. {{ removing.problem.message }}</p>
                <template #choice>
                    <button class="danger" type="button" :aria-disabled="removing.busy" @click="removing.run()">
                        Remove
                    </button>
                </template>
            </Ask>
        </template>
    </main>
</template>

<style>
.correction {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 1rem;
}
.correction legend {
    margin-bottom: 0.375rem;
    font-weight: 600;
}
.correction-end {
    padding-top: 1rem;
    border-top: 1px solid var(--wn-line);
}
</style>
