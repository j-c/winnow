<script setup lang="ts">
import { ref, useTemplateRef } from 'vue'
import { forgetRatings, type useRatings } from '../api/taste'
import type { Rating } from '../api/types'
import { followWithOlder } from '../library/older'
import Ask from '../parts/Ask.vue'
import Failed from '../parts/Failed.vue'
import Loading from '../parts/Loading.vue'
import VerdictWord from '../parts/VerdictWord.vue'
import { useTask } from '../state/task'
import { reasonWords, verdictWord } from '../text/format'

/** Everything the owner has rated, newest first, also what they said about gists that are deleted. */
const props = defineProps<{ query: ReturnType<typeof useRatings> }>()
const { rows, total, data, error, refetch, isFetchingNextPage, isFetchNextPageError, fetchNextPage } = props.query
followWithOlder(useTemplateRef('end'), props.query)

const about = (rating: Rating) =>
    [...rating.reasons.map(reasonWords), ...(rating.watched ? ['Watched'] : [])].join(' · ')

const asking = ref(false)
const forgetting = useTask(async () => {
    await forgetRatings()
    asking.value = false
})
function ask() {
    forgetting.problem = null
    asking.value = true
}
</script>

<template>
    <Failed v-if="!data && error" what="Your ratings could not be loaded." :problem="error" @again="refetch()" />
    <Loading v-else-if="!data" />
    <p v-else-if="rows.length === 0" class="muted">
        None yet. Agree with a suggestion on a gist, or say what it should have been.
    </p>
    <div class="ratings">
        <ul aria-label="Your ratings">
            <li v-for="rating in rows" :key="rating.id" class="rated">
                <p>
                    <RouterLink v-if="rating.itemId" class="rated-title" :to="`/items/${rating.itemId}`">{{
                        rating.title ?? rating.videoUrl
                    }}</RouterLink>
                    <template v-else>
                        <a class="rated-title" :href="rating.videoUrl" target="_blank" rel="noopener noreferrer">{{
                            rating.title ?? rating.videoUrl
                        }}</a>
                        <span class="muted small"> · gist deleted</span>
                    </template>
                </p>
                <p v-if="rating.maker" class="muted small">{{ rating.maker }}</p>
                <p class="small">
                    <VerdictWord whose="You" :verdict="rating.verdict" />
                    <span v-if="rating.suggested" class="muted">
                        {{
                            rating.suggested.verdict === rating.verdict
                                ? 'Winnow had suggested the same'
                                : `Winnow had suggested: ${verdictWord(rating.suggested.verdict)}`
                        }}
                    </span>
                </p>
                <p v-if="about(rating)" class="small">{{ about(rating) }}</p>
                <p v-if="rating.words" class="small">
                    <q>{{ rating.words }}</q>
                </p>
                <RouterLink
                    class="button quiet small"
                    :to="`/taste/ratings/${rating.id}`"
                    :aria-label="`Correct or remove the rating of “${rating.title ?? rating.videoUrl}”`"
                    >Correct or remove</RouterLink
                >
            </li>
        </ul>
        <Failed
            v-if="isFetchNextPageError"
            what="Older ratings could not be loaded."
            :problem="error"
            @again="fetchNextPage()"
        />
        <Loading v-else-if="isFetchingNextPage" />
        <div ref="end" class="library-end" aria-hidden="true"></div>
    </div>
    <p v-if="rows.length > 0"><button type="button" @click="ask">Forget all ratings…</button></p>
    <Ask
        v-if="asking"
        :title="total === 1 ? 'Forget your one rating?' : `Forget all ${total} ratings?`"
        stay="Cancel"
        @close="asking = false"
    >
        <p>
            With those of deleted gists goes everything that was kept for them. Gists in your library and your
            description stay. Export your ratings first if you may want them again.
        </p>
        <p v-if="forgetting.problem" class="error" role="alert">
            Nothing was forgotten. {{ forgetting.problem.message }}
        </p>
        <template #choice>
            <button class="danger" type="button" :aria-disabled="forgetting.busy" @click="forgetting.run()">
                {{ total === 1 ? 'Forget it' : 'Forget them' }}
            </button>
        </template>
    </Ask>
</template>

<style>
.ratings {
    position: relative;
}
.rated {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.25rem;
    padding: 0.375rem 0 0.25rem;
}
.rated + .rated {
    border-top: 1px solid var(--wn-line);
}
.rated-title {
    display: inline-flex;
    align-items: center;
    min-width: var(--target); /* a title may be one short word */
    min-height: var(--target);
    font-weight: 600;
    line-height: 1.35;
}
.rated .button {
    justify-self: start;
    padding-inline: 0;
}
</style>
