<script setup lang="ts">
import { onActivated, useTemplateRef } from 'vue'
import { useRoute } from 'vue-router'
import { api } from '../api/client'
import { useDescription, useRatings } from '../api/taste'
import { keepPlace } from '../layout/place'
import Failed from '../parts/Failed.vue'
import { useTask } from '../state/task'
import { useTitle } from '../title'
import DescriptionForm from './DescriptionForm.vue'
import RatingsList from './RatingsList.vue'

/** What Winnow knows about the owner's taste. The page stays while another is open, so that one comes back to the same rating. */
const route = useRoute()
useTitle(() => (route.name === 'taste' ? 'Your taste' : undefined))
keepPlace(useTemplateRef('root'), '.taste > h1, .taste > p, section > h2, section > p, .description > *, .rated')

const description = useDescription()
const ratings = useRatings()
let isNew = true
onActivated(() => {
    if (!isNew) {
        void description.refetch()
        void ratings.refetch()
    }
    isNew = false
})

const exporting = useTask(async () => {
    await api.checkSession() // without one the browser would save the refusal as a file
    const link = document.createElement('a')
    link.href = '/api/v1/taste/export'
    link.download = ''
    link.click()
})
</script>

<template>
    <main id="content" ref="root" class="page taste" tabindex="-1">
        <h1 tabindex="-1">Your taste</h1>
        <p>
            What Winnow knows about what is worth your time. Every suggestion is made with it; what a gist says never
            depends on it.
        </p>
        <section>
            <h2>In your words</h2>
            <DescriptionForm :query="description" />
        </section>
        <section>
            <h2>Your ratings</h2>
            <RatingsList :query="ratings" />
        </section>
        <section>
            <h2>Does it help?</h2>
            <p>
                Have everything you rated judged again, with the default taste and with yours, and see which agrees with
                you more often.
            </p>
            <p><RouterLink class="button" to="/taste/check">Check</RouterLink></p>
        </section>
        <section>
            <h2>Take it with you</h2>
            <p>
                One file that you can read without Winnow, with your description and every rating and what it was given
                on. For deleted gists that includes the captions, so it can be large.
            </p>
            <Failed
                v-if="exporting.problem"
                what="Nothing was exported."
                :problem="exporting.problem"
                @again="exporting.run()"
            />
            <p v-else>
                <button type="button" :aria-disabled="exporting.busy" @click="exporting.run()">Export</button>
            </p>
        </section>
    </main>
</template>

<style>
.taste {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 1rem;
}
.taste section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.75rem;
    padding-top: 1.25rem;
    border-top: 1px solid var(--wn-line);
}
.as-written {
    white-space: pre-line;
}
</style>
