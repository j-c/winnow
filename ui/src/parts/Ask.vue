<script setup lang="ts">
import { onBeforeUnmount, onMounted, useId, useTemplateRef } from 'vue'

/**
 * A question, or the opened strip: a dialog of the browser, which keeps the focus inside, closes with Escape and gives the focus back.
 * The way out that changes nothing has the focus first.
 */
defineProps<{ title: string; stay?: string; close?: string }>()
const emit = defineEmits<{ close: [] }>()

const heading = useId()
const dialog = useTemplateRef('dialog')
const stayButton = useTemplateRef('stay-button')
onMounted(() => {
    dialog.value!.showModal()
    stayButton.value?.focus()
})
// The browser gives the focus back only when the dialog is closed before it is removed.
onBeforeUnmount(() => dialog.value?.close())
</script>

<template>
    <dialog ref="dialog" class="ask" :aria-labelledby="heading" @cancel.prevent="emit('close')">
        <div class="ask-head">
            <h2 :id="heading">{{ title }}</h2>
            <button v-if="close" class="quiet" type="button" @click="emit('close')">{{ close }}</button>
        </div>
        <slot />
        <div v-if="stay" class="actions">
            <button ref="stay-button" type="button" @click="emit('close')">{{ stay }}</button>
            <slot name="choice" />
        </div>
    </dialog>
</template>

<style>
.ask {
    width: min(30rem, calc(100vw - 2rem));
    max-height: calc(100dvh - 2rem);
    overflow-y: auto;
    padding: 1.25rem;
    border: 1px solid var(--wn-field-line);
    border-radius: 1rem;
    background: var(--wn-surface);
    color: var(--wn-text);
}
.ask[open] {
    display: grid;
    gap: 1rem;
}
.ask-head {
    display: flex;
    align-items: center;
    justify-content: space-between;
}
.ask::backdrop {
    background: rgb(0 0 0 / 0.5);
}
</style>
