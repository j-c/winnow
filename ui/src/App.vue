<script setup lang="ts">
import { announcement } from './layout/announce'
import SignedOutNotice from './layout/SignedOutNotice.vue'
import TopBar from './layout/TopBar.vue'
import Ask from './parts/Ask.vue'
import { question } from './state/leaving'
import { isLeft } from './state/session'

function skipToContent() {
    document.getElementById('content')?.focus()
}
</script>

<template>
    <template v-if="!isLeft">
        <a class="skip-link button" href="#content" @click.prevent="skipToContent">Skip to the content</a>
        <p class="visually-hidden" role="status">{{ announcement }}</p>
        <TopBar />
        <RouterView v-slot="{ Component }">
            <!-- The library and the settings stay as they are while another page is open, with all that was loaded. -->
            <KeepAlive :include="['Columns', 'SettingsFrame']"><component :is="Component" /></KeepAlive>
        </RouterView>
        <SignedOutNotice />
        <Ask v-if="question" title="Leave without saving?" stay="Stay" @close="question?.(false)">
            <p>What you typed here is not saved. When you leave, it is gone.</p>
            <template #choice>
                <button class="danger" type="button" @click="question?.(true)">Leave without saving</button>
            </template>
        </Ask>
    </template>
</template>

<style>
/* layout/place.ts keeps the place, the same way in every browser. One that does it too would correct what is right already. */
#app,
[data-scrolls] {
    overflow-anchor: none;
}
.skip-link {
    position: fixed;
    top: 0.375rem;
    left: 0.5rem;
    z-index: 20;
}
.skip-link:not(:focus) {
    transform: translateY(-200%);
}
</style>
