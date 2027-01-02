<script setup lang="ts">
import { useDescription, useRatings } from '../api/taste'
import Failed from '../parts/Failed.vue'
import Loading from '../parts/Loading.vue'
import { useTask } from '../state/task'
import DescriptionForm from '../taste/DescriptionForm.vue'
import { count } from '../text/format'
import { download } from './download'

/**
 * What Winnow knows about the owner's taste (spec 003), as a group of the settings. The ratings themselves have a page of their own
 * (spec 010, FR-006): here they are only counted.
 */
const description = useDescription()
const { data: ratings, error: ratingsError, refetch: readRatings, total } = useRatings()

const exporting = useTask(() => download('/api/v1/taste/export'))
</script>

<template>
    <div class="settings-sections">
        <p class="muted">
            What Winnow knows about what is worth your time. Every suggestion is made with it; what a gist says never
            depends on it.
        </p>
        <section>
            <h2>In your words</h2>
            <DescriptionForm :query="description" />
        </section>
        <section class="rated-count">
            <h2>Your ratings</h2>
            <Failed
                v-if="!ratings && ratingsError"
                what="Your ratings could not be loaded."
                :problem="ratingsError"
                @again="readRatings()"
            />
            <Loading v-else-if="!ratings" />
            <p v-else-if="total === 0" class="muted">
                None yet. Agree with a suggestion on a gist, or say what it should have been.
            </p>
            <p v-else>What you said about {{ count(total, 'gist') }}. Each rating can be corrected or removed.</p>
            <p><RouterLink class="button" to="/taste/ratings">See your ratings</RouterLink></p>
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
    </div>
</template>
