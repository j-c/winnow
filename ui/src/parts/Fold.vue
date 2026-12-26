<script setup lang="ts">
import { useId } from 'vue'

/** A part that is closed at first. What is in it is only drawn while it is open. */
withDefaults(defineProps<{ title: string; level?: 2 | 3 | 4 }>(), { level: 2 })
const open = defineModel<boolean>('open', { default: false })
const content = useId()
</script>

<template>
    <section class="fold">
        <component :is="`h${level}`">
            <button
                type="button"
                class="fold-button"
                :aria-expanded="open"
                :aria-controls="content"
                @click="open = !open"
            >
                <svg aria-hidden="true" viewBox="0 0 12 12" width="12" height="12"><path d="M4 2l4 4-4 4" /></svg>
                {{ title }}
            </button>
        </component>
        <div :id="content" class="fold-content" :hidden="!open"><slot v-if="open" /></div>
    </section>
</template>

<style>
.fold-button {
    justify-content: flex-start;
    padding: 0.375rem 0;
    border-color: transparent;
    background: none;
    font-weight: 600;
    text-align: left;
}
.fold-button svg {
    flex: none;
    fill: none;
    stroke: currentColor;
    stroke-width: 2;
    transition: transform 0.15s;
}
.fold-button[aria-expanded='true'] svg {
    transform: rotate(90deg);
}
.fold-content:not([hidden]) {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.75rem;
}
</style>
