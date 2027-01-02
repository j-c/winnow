<script setup lang="ts">
import { useTemplateRef, watch } from 'vue'
import { startCheck, stopCheck, useCheck } from '../api/taste'
import { announce } from '../layout/announce'
import { keepPlace } from '../layout/place'
import Failed from '../parts/Failed.vue'
import Loading from '../parts/Loading.vue'
import { useTask } from '../state/task'
import { count } from '../text/format'
import { useTitle } from '../title'
import CheckResult from './CheckResult.vue'

/** Has everything that was rated judged again, to see whether the owner's taste helps (003 US5). It is followed over the live stream. */
useTitle('Does it help?')
keepPlace(useTemplateRef('root'), '.check > *')
const { data: check, error, refetch } = useCheck()
watch(check, (now, before) => {
    if (!now || !before) return
    if (now.latest?.finishedAt !== before.latest?.finishedAt) announce('The check is done.')
    else if (now.unfinished && now.unfinished.startedAt !== before.unfinished?.startedAt)
        announce('The check has stopped.')
})
const starting = useTask(startCheck)
const stopping = useTask(stopCheck)
</script>

<template>
    <main id="content" ref="root" class="page check" tabindex="-1">
        <h1 tabindex="-1">Does it help?</h1>
        <p>
            Winnow judges everything you have rated again: once with the description that comes with it and no ratings,
            and once with your description and your other ratings. Then it counts how often each agrees with you. Your
            gists, suggestions and ratings stay as they are.
        </p>
        <Failed v-if="!check && error" what="The check could not be loaded." :problem="error" @again="refetch()" />
        <Loading v-else-if="!check" />
        <template v-else>
            <section v-if="check.running" class="note stack">
                <p role="status">Checking… {{ check.running.done }} of {{ check.running.total }}</p>
                <progress :max="check.running.total" :value="check.running.done" aria-label="Gists judged"></progress>
                <p class="muted small">It goes on when you leave this page, and new videos are not held up.</p>
                <div class="actions">
                    <button type="button" :aria-disabled="stopping.busy" @click="stopping.run()">Stop</button>
                    <span v-if="stopping.problem" class="error" role="alert"
                        >Not stopped. {{ stopping.problem.message }}</span
                    >
                </div>
            </section>
            <p v-else-if="check.unfinished" class="note">
                The last check was {{ check.unfinished.state === 'stopped' ? 'stopped' : 'interrupted' }} after
                {{ check.unfinished.done }} of {{ check.unfinished.total }}.
            </p>
            <CheckResult v-if="check.latest" :title="check.running ? 'Last result' : 'Result'" :result="check.latest" />
            <section v-if="!check.running" class="stack">
                <h2>{{ check.latest ? 'Check again' : 'Start a check' }}</h2>
                <p v-if="check.plan.gists === 0" class="muted">
                    You have not rated anything yet, so there is nothing to compare with.
                </p>
                <template v-else>
                    <p>
                        It will judge {{ count(check.plan.gists, 'gist') }} twice, with
                        {{ count(check.plan.modelCalls, 'model call') }} in all. A call that fails is made again, which
                        comes on top.
                        <template v-if="check.plan.missingAdditions > 0">
                            {{ count(check.plan.missingAdditions, 'gist') }}
                            {{ check.plan.missingAdditions === 1 ? 'has' : 'have' }} no list of what watching adds yet.
                            It is written first, and kept.
                        </template>
                    </p>
                    <div class="actions">
                        <button class="primary" type="button" :aria-disabled="starting.busy" @click="starting.run()">
                            Start
                        </button>
                        <span v-if="starting.problem" class="error" role="alert"
                            >Not started. {{ starting.problem.message }}</span
                        >
                    </div>
                </template>
            </section>
        </template>
        <p><RouterLink class="button quiet" to="/settings/system">Back to the settings</RouterLink></p>
    </main>
</template>

<style>
.check {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 1.25rem;
}
.check progress {
    width: 100%;
    height: 0.625rem;
    accent-color: var(--wn-text);
}
.check > p > .quiet {
    padding-inline: 0;
}
</style>
