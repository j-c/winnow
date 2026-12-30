<script setup lang="ts">
import { nextTick, useTemplateRef } from 'vue'
import { answer, install, offer } from '../state/installing'
import { useTask } from '../state/task'

/** The only place that offers to install Winnow (008 FR-030). The browser asks once, so after that there are words instead of the button. */
const said = useTemplateRef('said')

const asking = useTask(install)
async function run() {
    if (!(await asking.run())) return
    await nextTick()
    said.value?.focus() // the button that had it is gone
}
</script>

<template>
    <p v-if="offer">
        <button type="button" class="primary" :aria-disabled="asking.busy" @click="run()">Install Winnow</button>
    </p>
    <p v-else-if="answer" ref="said" tabindex="-1">
        {{ answer === 'accepted' ? 'Your browser installs Winnow now.' : 'Winnow was not installed.' }}
    </p>
</template>
