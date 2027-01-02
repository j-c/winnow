<script setup lang="ts">
import { onDeactivated, onUnmounted, ref } from 'vue'
import { longestDescription, resetDescription, saveDescription, type useDescription } from '../api/taste'
import Ask from '../parts/Ask.vue'
import DraftField from '../parts/DraftField.vue'
import Failed from '../parts/Failed.vue'
import Fold from '../parts/Fold.vue'
import Loading from '../parts/Loading.vue'
import { createDraft } from '../state/drafts'
import { useTask } from '../state/task'
import { number } from '../text/format'

/** The description of what is worth the owner's time, and the way back to the one that comes with Winnow. */
const props = defineProps<{ query: ReturnType<typeof useDescription> }>()
const { data: description, error, refetch } = props.query

const text = createDraft({ saved: () => description.value?.text ?? '', send: saveDescription })
// It is only left after the question whether to leave it, and may stay aside meanwhile (SettingsFrame.vue).
onDeactivated(() => text.discard())
onUnmounted(() => text.discard())

const asking = ref(false)
const resetting = useTask(async () => {
    await resetDescription()
    text.discard()
    asking.value = false
})
function ask() {
    resetting.problem = null
    asking.value = true
}
</script>

<template>
    <Failed
        v-if="!description && error"
        what="Your description could not be loaded."
        :problem="error"
        @again="refetch()"
    />
    <Loading v-else-if="!description" />
    <div v-else class="description">
        <p v-if="description.isDefault" class="muted">
            This is the description that comes with Winnow. Change it to say what is worth <em>your</em> time, and when
            to watch, skim or skip.
        </p>
        <div v-if="description.defaultChanged" class="note">
            <p>The description that comes with Winnow has changed since you wrote yours.</p>
            <Fold title="Read it" :level="4"
                ><p class="as-written">{{ description.defaultText }}</p></Fold
            >
        </div>
        <DraftField label="What is worth your time?" :draft="text" :rows="12">
            <template #help>
                Up to {{ number(longestDescription) }} characters, in any language. It counts from the next suggestion
                on. Gists you have keep their suggestion until you have it made again.
            </template>
            <template #actions>
                <button v-if="!description.isDefault" type="button" @click="ask">Back to the default…</button>
            </template>
        </DraftField>
        <Ask v-if="asking" title="Go back to the default description?" stay="Cancel" @close="asking = false">
            <p>
                What you wrote is deleted, also where Winnow noted which description a suggestion was made with. Your
                ratings stay. Export it first if you may want it again.
            </p>
            <h3>The default</h3>
            <p class="as-written">{{ description.defaultText }}</p>
            <p v-if="resetting.problem" class="error" role="alert">
                Nothing was changed. {{ resetting.problem.message }}
            </p>
            <template #choice>
                <button class="danger" type="button" :aria-disabled="resetting.busy" @click="resetting.run()">
                    Use the default
                </button>
            </template>
        </Ask>
    </div>
</template>

<style>
.description {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.75rem;
}
</style>
