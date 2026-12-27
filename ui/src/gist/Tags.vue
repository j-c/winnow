<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useTemplateRef, watch } from 'vue'
import { layout } from '../layout/layout'
import { count } from '../text/format'
import { howMany, rowsOf } from './tags'

/**
 * What the gist is about, in one line with what stands before it. While it is closed, only as many as fit two rows of that line, and how
 * many more there are (005 FR-012, FR-013).
 */
const props = defineProps<{ tags: string[]; all: boolean }>()
const list = useTemplateRef('list')
const shown = ref(props.tags.length)
const isTight = ref(false)
const more = computed(() => props.tags.length - shown.value)

const rows = () => {
    // Only what takes up room: the words for screen readers stand nowhere.
    const items = [...list.value!.parentElement!.children].flatMap((part) =>
        part === list.value ? [...part.children] : part,
    )
    return rowsOf(items.map((item) => item.getBoundingClientRect().left))
}

/** Everything in it happens before the next frame, so nobody sees it try. */
let turn = 0
async function fit() {
    const mine = ++turn
    const isCurrent = () => mine === turn && list.value !== null
    isTight.value = false
    if (props.all) {
        shown.value = props.tags.length
        return
    }
    const found = await howMany(props.tags.length, layout.value, async (tried) => {
        shown.value = tried
        await nextTick()
        return !isCurrent() || rows() <= 2
    })
    if (isCurrent()) isTight.value = found.isTight
}

watch([() => props.tags, () => props.all, layout], fit, { flush: 'post' })
const observer = new ResizeObserver(() => requestAnimationFrame(() => list.value && fit()))
onMounted(() => {
    void fit()
    observer.observe(list.value!.parentElement!)
})
onBeforeUnmount(() => observer.disconnect())
</script>

<template>
    <!-- The role says again what it is: Safari forgets it for a list without bullets. -->
    <ul ref="list" class="tags" role="list" aria-label="Tags">
        <li v-for="tag in tags.slice(0, shown)" :key="tag" class="tag" :class="{ tight: isTight }">{{ tag }}</li>
        <li v-if="more > 0" class="muted small">
            <span aria-hidden="true">+{{ more }}</span
            ><span class="visually-hidden">{{ count(more, 'more tag') }}</span>
        </li>
    </ul>
</template>

<style>
.tags {
    display: contents; /* the tags stand in the same rows as the verdict */
}
.tag {
    max-width: 100%;
    overflow: hidden;
    padding: 0 0.5rem;
    border: 1px solid transparent; /* to be seen where a system drops the colours */
    border-radius: 0.25rem;
    background: var(--wn-line);
    color: var(--wn-text-muted);
    font-size: 0.8125rem;
    line-height: 1.375rem;
    text-overflow: ellipsis;
    white-space: nowrap;
}
.tag.tight {
    max-width: calc(100% - 2.25rem); /* there has to be room for the number of the others */
}
</style>
