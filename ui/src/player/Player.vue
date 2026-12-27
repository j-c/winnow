<script setup lang="ts">
import { computed, onMounted, toRef, useTemplateRef, watch } from 'vue'
import { library, useItem } from '../api/queries'
import VideoLink from '../gist/VideoLink.vue'
import VideoPicture from '../gist/VideoPicture.vue'
import { layout } from '../layout/layout'
import { player, standsIn } from './player'

/**
 * The video's place: its picture, or the player when it is open. It has its height from the start, so that the transcript below never moves
 * (004 FR-013). It is there without a gist as well, because the player is kept in it.
 */
const props = defineProps<{ id: string | undefined }>()
const { data: item, isError } = useItem(toRef(props, 'id'))
const isMissed = computed(() => props.id !== undefined && library.isMissed(props.id))
const isThere = computed(() => !isMissed.value && (item.value !== undefined || !isError.value))
const isOpen = computed(() => player.isOpen(props.id))

const host = useTemplateRef('host')
onMounted(() => standsIn(host.value!))

// Its page only says that the gist was deleted, so there is nothing left that is played.
watch(isMissed, (missed) => missed && player.leave())

// The focus does not get lost with the player that had it.
const box = useTemplateRef('box')
let hadFocus: string | undefined
watch(isOpen, () => (hadFocus = box.value?.contains(document.activeElement) ? props.id : undefined), { flush: 'sync' }) // before it is gone
watch(
    isOpen,
    (open) => {
        if (!open && hadFocus !== undefined && hadFocus === props.id)
            document.querySelector<HTMLElement>('.play-video')?.focus({ preventScroll: true })
    },
    { flush: 'post' }, // when the picture is there again
)
</script>

<template>
    <div v-show="isThere">
        <template v-if="!isOpen && layout !== 'phone'">
            <VideoPicture v-if="item" :item="item" />
            <div v-else class="video-box">
                <div class="video-screen"></div>
                <div class="video-row"></div>
            </div>
        </template>
        <div v-show="isOpen" ref="box" class="video-box">
            <div ref="host" class="video-screen"></div>
            <div class="video-row">
                <VideoLink v-if="item" :item="item" />
                <button class="close-player" type="button" aria-label="Close player" @click="player.close()">
                    <svg aria-hidden="true" viewBox="0 0 12 12" width="14" height="14">
                        <path d="M2 2l8 8M10 2l-8 8" />
                    </svg>
                </button>
            </div>
        </div>
    </div>
</template>

<style>
.video-screen iframe {
    display: block;
    width: 100%;
    height: 100%;
    border: 0;
}
.close-player svg {
    flex: none;
    fill: none;
    stroke: currentColor;
    stroke-width: 1.5;
    stroke-linecap: round;
}
</style>
