<script setup lang="ts">
import { onActivated, useTemplateRef } from 'vue'
import { useRoute } from 'vue-router'
import { useDescription, useRatings } from '../api/taste'
import { keepPlace } from '../layout/place'
import Failed from '../parts/Failed.vue'
import { build } from '../state/session'
import { useTask } from '../state/task'
import DescriptionForm from '../taste/DescriptionForm.vue'
import RatingsList from '../taste/RatingsList.vue'
import { useTitle } from '../title'
import AddingVideos from './AddingVideos.vue'
import { download } from './download'

/**
 * The settings: what Winnow knows about the owner's taste, how to add videos from elsewhere, and at the end which Winnow this is. The page stays
 * while another is open, so that one comes back to the same rating.
 */
const route = useRoute()
useTitle(() => (route.name === 'settings' ? 'Settings' : undefined))
keepPlace(useTemplateRef('root'), '.settings > h1, section > :is(h2, h3, p), .description > *, .rated')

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

const exporting = useTask(() => download('/api/v1/taste/export'))
</script>

<template>
    <main id="content" ref="root" class="page settings" tabindex="-1">
        <h1 tabindex="-1">Settings</h1>
        <section>
            <h2>Your taste</h2>
            <p>
                What Winnow knows about what is worth your time. Every suggestion is made with it; what a gist says
                never depends on it.
            </p>
            <section>
                <h3>In your words</h3>
                <DescriptionForm :query="description" />
            </section>
            <section>
                <h3>Your ratings</h3>
                <RatingsList :query="ratings" />
            </section>
            <section>
                <h3>Does it help?</h3>
                <p>
                    Have everything you rated judged again, with the default taste and with yours, and see which agrees
                    with you more often.
                </p>
                <p><RouterLink class="button" to="/taste/check">Check</RouterLink></p>
            </section>
            <section>
                <h3>Take it with you</h3>
                <p>
                    One file that you can read without Winnow, with your description and every rating and what it was
                    given on. For deleted gists that includes the captions, so it can be large.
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
        </section>
        <AddingVideos />
        <p v-if="build" class="muted small">{{ build }}</p>
    </main>
</template>

<style>
.settings,
.settings > section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 1rem;
}
.settings > section > h2 {
    font-size: 1.1875rem;
}
.settings section section {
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
