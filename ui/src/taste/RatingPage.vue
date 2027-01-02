<script setup lang="ts">
import { computed, ref, toRef, useTemplateRef } from 'vue'
import { useRouter } from 'vue-router'
import { Problem } from '../api/client'
import { correctorOf, removeRating, useRating } from '../api/taste'
import { keepPlace } from '../layout/place'
import Ask from '../parts/Ask.vue'
import Failed from '../parts/Failed.vue'
import Loading from '../parts/Loading.vue'
import NotSaved from '../parts/NotSaved.vue'
import RatingButtons from '../parts/RatingButtons.vue'
import Saving from '../parts/Saving.vue'
import { useTask } from '../state/task'
import { verdictWord } from '../text/format'
import { useTitle } from '../title'

/** Corrects one rating, also when its gist was deleted. Each tap is saved at once, as on a gist. */
const props = defineProps<{ id: string }>()
const router = useRouter()
const { data: rating, error, refetch } = useRating(toRef(props, 'id'))
const isNotThere = computed(() => error.value instanceof Problem && error.value.status === 404)
useTitle(() => (isNotThere.value ? 'No such rating' : rating.value ? 'Your rating' : undefined))
keepPlace(useTemplateRef('root'), '.correction > :not(.rating), .rating > *')

const rater = correctorOf(props.id)

const asking = ref(false)
const removing = useTask(async () => {
    await removeRating(props.id)
    asking.value = false
    await router.replace('/settings/ratings')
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
                <p>Go back to <RouterLink to="/settings/ratings">your ratings</RouterLink>.</p>
            </template>
            <Failed v-else-if="error" what="This rating could not be loaded." :problem="error" @again="refetch()" />
            <Loading v-else />
        </template>
        <template v-else>
            <div class="correction-head">
                <h1 tabindex="-1">Your rating</h1>
                <Saving :rater="rater" />
            </div>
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
            <RatingButtons :rater="rater" :rating="rating" />
            <NotSaved :rater="rater" />
            <div class="actions correction-end">
                <RouterLink class="button" to="/settings/ratings">Back to your ratings</RouterLink>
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
.correction-head {
    display: flex;
    align-items: center;
    justify-content: space-between;
}
.correction-end {
    padding-top: 1rem;
    border-top: 1px solid var(--wn-line);
}
</style>
