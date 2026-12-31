<script setup lang="ts">
import { computed, onBeforeUpdate, onUpdated, ref, useTemplateRef, watch } from 'vue'
import { useOfferedTags } from '../api/queries'
import Failed from '../parts/Failed.vue'
import Loading from '../parts/Loading.vue'
import { count, number } from '../text/format'
import { PAUSE, search } from './search'

/** The tags of what was found, to choose from. They stay after a choice, for the next one (contracts/ui.md, "Tags"). */
const props = defineProps<{ withSimilar: boolean }>()

const typed = ref('')
const like = ref('')
watch(typed, (now, _, stop) => {
    const timer = setTimeout(() => (like.value = now.trim()), now === '' ? 0 : PAUSE)
    stop(() => clearTimeout(timer))
})
const { data, error, refetch } = useOfferedTags(like, () => props.withSimilar)

/** Between the two ends of a press nothing moves, or it would hit nothing: a browser wants both on the same button. */
const isHeld = ref(false)
let after: ReturnType<typeof setTimeout> | undefined
function hold() {
    clearTimeout(after)
    isHeld.value = true
}
function letGo() {
    clearTimeout(after)
    isHeld.value = false
}
/** A finger is gone before its click comes. A mouse that goes away while it is pressed has none. */
function letGoSoon() {
    clearTimeout(after)
    after = setTimeout(letGo, 300)
}
const found = computed<typeof data.value>((before) => (isHeld.value && before ? before : data.value))

/** The chosen ones come first. One that no gist has any more stays chosen, with 0, until the owner takes it away. */
const tags = computed(() => {
    const offered = found.value?.tags ?? []
    const chosen = search.tags.map((name) => offered.find((tag) => tag.name === name) ?? { name, count: 0 })
    return [
        // Whether a chosen one fits what is typed here is known to the server.
        ...chosen.filter((tag) => like.value === '' || offered.includes(tag)),
        ...offered.filter((tag) => !search.tags.includes(tag.name)),
    ]
})
const more = computed(() => (found.value ? found.value.total - found.value.tags.length : 0))
const hasUntagged = computed(() => like.value === '' && (search.untagged || (found.value?.untagged ?? 0) > 0))

// A choice puts a tag in another place, and what moves in a page loses the focus.
const list = useTemplateRef('list')
const buttons = () => [...(list.value?.querySelectorAll<HTMLElement>('button') ?? [])]
let focused: string | undefined
onBeforeUpdate(() => (focused = buttons().find((button) => button === document.activeElement)?.dataset['tag']))
onUpdated(() => {
    const all = buttons()
    if (focused === undefined || all.some((button) => button === document.activeElement)) return
    const next = all.find((button) => button.dataset['tag'] === focused) ?? all[0]
    next?.focus()
})
</script>

<template>
    <div class="tag-choice">
        <div class="search-field">
            <span class="face" aria-hidden="true"></span>
            <input
                v-model="typed"
                type="text"
                aria-label="Find a tag"
                placeholder="Find a tag"
                autocomplete="off"
                autocapitalize="off"
                spellcheck="false"
                maxlength="100"
            />
        </div>
        <Failed v-if="!found && error" what="The tags could not be loaded." :problem="error" @again="refetch()" />
        <Loading v-else-if="!found" />
        <p v-else-if="tags.length === 0 && !hasUntagged" class="muted small">
            {{ like === '' ? 'No tags here.' : 'No tag like this.' }}
        </p>
        <template v-else>
            <div
                ref="list"
                class="tag-list"
                role="group"
                aria-label="Tags"
                @pointerdown.left="hold"
                @pointerleave="letGoSoon"
                @click="letGo"
            >
                <button
                    v-for="tag in tags"
                    :key="tag.name"
                    class="tag-button"
                    type="button"
                    :data-tag="tag.name"
                    :aria-pressed="search.tags.includes(tag.name)"
                    @click="search.toggleTag(tag.name)"
                >
                    <span class="face tag-label">
                        <span class="tag-name">{{ tag.name }}</span>
                        <span class="tag-number" aria-hidden="true">{{ number(tag.count) }}</span>
                        <span class="visually-hidden">, {{ count(tag.count, 'gist') }}</span>
                    </span>
                </button>
                <button
                    v-if="hasUntagged"
                    class="tag-button"
                    type="button"
                    data-tag=""
                    :aria-pressed="search.untagged"
                    @click="search.toggleUntagged()"
                >
                    <span class="face tag-label untagged">
                        <span class="tag-name">Without tags</span>
                        <span class="tag-number" aria-hidden="true">{{ number(found.untagged) }}</span>
                        <span class="visually-hidden">, {{ count(found.untagged, 'gist') }}</span>
                    </span>
                </button>
            </div>
            <p v-if="more > 0" class="muted small">{{ number(more) }} more. Type to find them.</p>
        </template>
    </div>
</template>

<style>
.tag-choice {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: 0.25rem;
}
/* Three and a half rows: the half one shows that there are more. */
.tag-list {
    display: flex;
    flex-wrap: wrap;
    gap: 0 0.375rem;
    max-height: calc(3.5 * var(--target));
    margin-inline: -3px;
    padding-inline: 3px; /* room for the ring of the focus */
    overflow-y: auto;
    overscroll-behavior: contain;
}
.tag-button {
    max-width: 100%;
}
/* Flat, so that many of them look light. */
.face.tag-label {
    gap: 0.375rem;
    min-width: 0;
    height: 1.625rem;
    padding: 0 0.5rem;
    border-color: transparent; /* to be seen where a system drops the colours */
    border-radius: 0.375rem;
    background: var(--wn-line);
    font-size: 0.8125rem;
}
.tag-name {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.tag-number {
    color: var(--wn-text-muted);
}
.tag-button[aria-pressed='true'] .tag-number {
    color: inherit;
}
.untagged .tag-name {
    font-style: italic; /* no tag, but the lack of any */
}
</style>
