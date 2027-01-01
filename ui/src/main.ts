import { VueQueryPlugin } from '@tanstack/vue-query'
import { createApp } from 'vue'
import { api } from './api/client'
import { library, live, queryClient } from './api/queries'
import App from './App.vue'
import { announce } from './layout/announce'
import { followWindow } from './layout/layout'
import { followPresses } from './layout/press'
import { takeArrival } from './library/arrived'
import { router } from './routes'
import { holdBackOffer } from './state/installing'
import { askBeforeClosing } from './state/leaving'
import { followSession } from './state/session'
import { nameOf, statusWords } from './text/format'

holdBackOffer()
followWindow()
followPresses()
api.onSignedOut = () => live.signedOut()
// What becomes of a video is said, wherever one is in Winnow. The open gist says all of its steps itself.
library.onOver = ({ id, status, video }) => {
    if (router.currentRoute.value.params['id'] !== id) announce(`${nameOf(video)}: ${statusWords(status)}`)
}
askBeforeClosing()
followSession()
live.start()
createApp(App).use(router).use(VueQueryPlugin, { queryClient }).mount('#app')
void router.isReady().then(() => takeArrival(router))

// Chrome on Android waits up to 5 seconds for a background script before it hands over what was shared, unless there is one (008, research
// R4). Browsers have none for pages without a secure address, and Winnow does not need it.
if ('serviceWorker' in navigator) {
    addEventListener('load', () => void navigator.serviceWorker.register('/sw.js').catch(() => {}))
}
