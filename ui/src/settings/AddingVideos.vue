<script setup lang="ts">
import { ref, useTemplateRef } from 'vue'
import { announce } from '../layout/announce'
import Failed from '../parts/Failed.vue'
import { isAndroid } from '../state/installing'
import { useTask } from '../state/task'
import { download } from './download'
import InstallWinnow from './InstallWinnow.vue'

/** How to send videos to Winnow straight from YouTube (008 FR-019, contracts/adding.md, "In the settings"). */
const address = location.origin
const isSecure = window.isSecureContext

const downloading = useTask(() => download('/add-to-winnow.zip'))

const canCopy = 'clipboard' in navigator // not without a secure address; the address can be marked and copied by hand
const written = useTemplateRef('written')
const copied = ref<'yes' | 'refused' | null>(null)
async function copy() {
    try {
        await navigator.clipboard.writeText(address)
        copied.value = 'yes'
        announce('Copied.')
    } catch {
        copied.value = 'refused'
        if (written.value) getSelection()?.selectAllChildren(written.value)
    }
}
</script>

<template>
    <section class="adding">
        <h2>Adding videos</h2>
        <p>You can send a video to Winnow straight from YouTube, without copying its link.</p>
        <section>
            <h3>On a computer</h3>
            <p>
                “Add to Winnow” is a button for Edge and Chrome. Right-click a video on YouTube and choose “Add to
                Winnow”, or press the button while you watch one. You stay on YouTube.
            </p>
            <Failed
                v-if="downloading.problem"
                what="Nothing was downloaded."
                :problem="downloading.problem"
                @again="downloading.run()"
            />
            <p v-else>
                <button type="button" :aria-disabled="downloading.busy" @click="downloading.run()">
                    Download the button
                </button>
            </p>
            <ol class="steps">
                <li>
                    Unpack the file into a folder that you keep. The browser reads the button from there whenever it
                    starts.
                </li>
                <li>
                    Open the browser's page for extensions. Its address is <code>edge://extensions</code> in Edge, and
                    <code>chrome://extensions</code> in Chrome.
                </li>
                <li>Switch on “Developer mode” there.</li>
                <li>Press “Load unpacked” and choose the folder.</li>
                <li>
                    Press the new button in the toolbar. It may be behind the puzzle piece, where you can pin it. It
                    asks for the address of your Winnow:
                    <span class="actions">
                        <code ref="written" class="own-address">{{ address }}</code>
                        <button v-if="canCopy" type="button" @click="copy()">
                            {{ copied === 'yes' ? 'Copied' : 'Copy' }}
                        </button>
                    </span>
                    <span v-if="copied === 'refused'" role="alert">
                        The browser does not let Winnow copy it. The address is marked, so that you can copy it.
                    </span>
                </li>
            </ol>
            <p>
                To update it, download it again, unpack it over the same folder, and press the reload arrow at the
                button on the page for extensions. It keeps the address.
            </p>
        </section>
        <section>
            <h3>On an Android phone</h3>
            <p>
                Installing puts Winnow among your phone's apps, with its own icon and window. It then also appears in
                the share menu, so you can send a video to Winnow straight from the YouTube app. It is the same Winnow
                with the same library: nothing is copied to the phone, and you can uninstall it like any other app.
            </p>
            <p v-if="!isSecure" class="note">
                You opened Winnow at an address that is not secure. A phone installs it only from one that begins with
                https.
            </p>
            <InstallWinnow v-if="isAndroid" />
            <ol class="steps">
                <li>Open these settings in Chrome on the phone.</li>
                <li>
                    Press “Install Winnow” here. If there is no such button, open Chrome's menu with the three dots and
                    choose “Add to Home screen”, then “Install”.
                </li>
                <li>In the YouTube app, press “Share” at a video and choose Winnow. It may be behind “More”.</li>
            </ol>
            <p>
                It has to be Chrome: Edge installs Winnow as well, but then it is not in the share menu. On an iPhone or
                iPad this does not work, because the share menu there takes no web pages.
            </p>
        </section>
    </section>
</template>

<style>
.steps {
    display: grid;
    gap: 0.5rem;
    padding-inline-start: 1.5rem;
    list-style: decimal;
}
.steps .actions {
    margin-top: 0.25rem;
}
.own-address {
    user-select: all; /* one press marks all of it */
}
</style>
