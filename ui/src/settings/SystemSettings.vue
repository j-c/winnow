<script setup lang="ts">
import { onActivated } from 'vue'
import { useDescription } from '../api/taste'
import Failed from '../parts/Failed.vue'
import { useTask } from '../state/task'
import DescriptionForm from '../taste/DescriptionForm.vue'
import { download } from './download'

/**
 * Settings of Winnow itself (spec 010): for now what it knows about the owner's taste (spec 003), the check of it and its export. The
 * theme and the models would join here. The settings may stay aside while another page is open, and then read the description again.
 */
const description = useDescription()
let isNew = true
onActivated(() => {
    if (!isNew) void description.refetch()
    isNew = false
})

const exporting = useTask(() => download('/api/v1/taste/export'))
</script>

<template>
    <div class="settings-sections">
        <section>
            <h2>Your taste</h2>
            <p>
                What Winnow knows about what is worth your time. Every suggestion is made with it; what a gist says
                never depends on it.
            </p>
            <DescriptionForm :query="description" />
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
            <h2>Export</h2>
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
