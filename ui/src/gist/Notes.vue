<script setup lang="ts">
import type { Gist } from '../api/types'
import { captionNote, clock } from '../text/format'

/** What the reader should know about the gist: parts that it does not cover, and how good its captions are. */
defineProps<{ gist: Gist }>()
</script>

<template>
    <p v-if="gist.completeness === 'partial'" class="note">
        This gist does not cover the whole video. Missing:
        {{ (gist.uncoveredRanges ?? []).map((r) => `${clock(r.startSeconds)}–${clock(r.endSeconds)}`).join(', ') }}.
    </p>
    <p v-if="captionNote(gist.captions, gist.language)" class="note">{{ captionNote(gist.captions, gist.language) }}</p>
</template>
