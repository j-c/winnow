<script setup lang="ts">
import { clock } from '../text/format'

/**
 * Leads back to what is playing, for whoever has scrolled away from it. It floats at the lower end of what is seen of the gist. Its room at
 * the end of the gist is always there, so nothing moves when it comes or goes, and it never leaves the gist, so it is never over the player.
 * @param seconds The time of the current key point, or null while there is nothing to go back to.
 */
defineProps<{ seconds: number | null }>()
defineEmits<{ back: [] }>()
</script>

<template>
    <div class="back-to-now">
        <button v-if="seconds !== null" class="primary" type="button" @click="$emit('back')">
            Back to now · {{ clock(seconds) }}
        </button>
    </div>
</template>

<style>
.back-to-now {
    position: sticky;
    bottom: 0;
    z-index: 2;
    display: flex;
    align-items: flex-start;
    justify-content: center;
    height: calc(var(--target) + 1rem);
    pointer-events: none;
}
.back-to-now button {
    pointer-events: auto;
    border-color: var(--wn-now-ring);
    background: var(--wn-now-fill);
    box-shadow: 0 2px 8px rgb(0 0 0 / 30%);
    color: var(--wn-on-now-fill);
    font-weight: 600;
    white-space: nowrap;
}
</style>
