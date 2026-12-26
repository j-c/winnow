<script setup lang="ts">
import type { Rater } from '../state/rating'

/** Why the last tap was not saved, and another try. */
defineProps<{ rater: Rater }>()
</script>

<template>
    <div v-if="rater.failed" class="actions" role="alert">
        <span class="error">Not saved. {{ rater.failed.message }}</span>
        <button type="button" @click="rater.again()">Try again</button>
    </div>
</template>
