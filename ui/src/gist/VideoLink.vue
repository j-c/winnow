<script setup lang="ts">
import { useVideoOpened } from './opened'

/** Opens the video beside Winnow, or in the YouTube app of a phone. An ordinary link, which also marks the video as watched. */
const props = defineProps<{ itemId: string; href: string }>()
const opened = useVideoOpened(() => props.itemId)
</script>

<template>
    <a :href="href" target="_blank" rel="noopener noreferrer" v-on="opened"><slot /></a>
</template>
