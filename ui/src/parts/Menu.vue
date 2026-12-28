<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref, useId, useTemplateRef, watch } from 'vue'

export type MenuEntry = { name: string; run: () => unknown; isBlocked?: boolean; isDanger?: boolean }

/**
 * Three dots that open a menu. The keys are those of every menu: the arrows, Home and End move in it, Escape closes it, and Tab goes on from
 * the dots. They have the focus again before something is chosen, so that a question that opens gives it back to them.
 */
defineProps<{ name: string; entries: MenuEntry[] }>()

const list = useId()
const root = useTemplateRef('root')
const dots = useTemplateRef('dots')
const isOpen = ref(false)
const choices = () => [...root.value!.querySelectorAll<HTMLElement>('[role=menuitem]')]

async function open(at: 0 | -1 = 0) {
    isOpen.value = true
    await nextTick()
    choices().at(at)?.focus()
}
function close() {
    dots.value!.focus({ preventScroll: true })
    isOpen.value = false
}
function choose(entry: MenuEntry) {
    if (entry.isBlocked) return
    close()
    entry.run()
}

function press(event: KeyboardEvent) {
    const { key } = event
    if (!isOpen.value) {
        if (key !== 'ArrowDown' && key !== 'ArrowUp') return
        void open(key === 'ArrowDown' ? 0 : -1)
    } else if (key === 'Tab')
        return close() // the browser goes on from the dots
    else if (key === 'Escape') close()
    else {
        const all = choices()
        const at = all.indexOf(document.activeElement as HTMLElement)
        const next = { ArrowDown: at + 1, ArrowUp: at < 0 ? -1 : at - 1, Home: 0, End: -1 }[key]
        if (next === undefined) return
        all.at(next % all.length)!.focus()
    }
    event.preventDefault()
}

// Whoever goes on elsewhere closes it, and keeps the focus there. A press in the player is not told to this page, but takes the focus from it.
const leave = (event: Event) => {
    if (event.type === 'blur' || !root.value!.contains(event.target as Node)) isOpen.value = false
}
const listen = (does: boolean) => {
    const change = does ? 'addEventListener' : 'removeEventListener'
    document[change]('pointerdown', leave, { capture: true })
    window[change]('blur', leave)
}
watch(isOpen, listen)
onBeforeUnmount(() => listen(false))

defineExpose({ focus: () => dots.value?.focus({ preventScroll: true }) })
</script>

<template>
    <div ref="root" class="menu" @keydown="press">
        <button
            ref="dots"
            class="quiet"
            type="button"
            aria-haspopup="menu"
            :aria-expanded="isOpen"
            :aria-controls="isOpen ? list : undefined"
            :aria-label="name"
            @click="isOpen ? close() : open()"
        >
            <svg aria-hidden="true" viewBox="0 0 16 16" width="18" height="18">
                <circle cx="2.5" cy="8" r="1.5" />
                <circle cx="8" cy="8" r="1.5" />
                <circle cx="13.5" cy="8" r="1.5" />
            </svg>
        </button>
        <div v-if="isOpen" :id="list" class="menu-list" role="menu" :aria-label="name">
            <button
                v-for="entry in entries"
                :key="entry.name"
                type="button"
                role="menuitem"
                tabindex="-1"
                :class="{ danger: entry.isDanger }"
                :aria-disabled="entry.isBlocked ?? false"
                @click="choose(entry)"
            >
                {{ entry.name }}
            </button>
        </div>
    </div>
</template>

<style>
.menu {
    position: relative;
    flex: none;
}
.menu svg {
    fill: currentColor;
}
.menu [aria-expanded='true'] {
    background: var(--wn-line);
}
/* Over the text and "Back to now", and under the docked player. */
.menu-list {
    position: absolute;
    top: calc(100% + 0.25rem);
    right: 0;
    z-index: 3;
    display: grid;
    min-width: 12rem;
    padding: 0.375rem;
    border: 1px solid var(--wn-field-line);
    border-radius: var(--radius);
    background: var(--wn-surface);
    box-shadow: 0 4px 16px rgb(0 0 0 / 30%);
}
.menu-list button {
    justify-content: flex-start;
    border-color: transparent;
    background: none;
    white-space: nowrap;
}
.menu-list button:hover {
    background: var(--wn-line);
}
.menu-list button:focus-visible {
    outline-offset: -3px;
}
.menu-list [aria-disabled='true'] {
    background: none;
    color: var(--wn-text-muted);
    cursor: default;
}
</style>
