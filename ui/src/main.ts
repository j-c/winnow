import { VueQueryPlugin } from '@tanstack/vue-query'
import { createApp } from 'vue'
import { api } from './api/client'
import { live, queryClient } from './api/queries'
import App from './App.vue'
import { followWindow } from './layout/layout'
import { takeArrival } from './library/arrived'
import { router } from './routes'
import { holdBackOffer } from './state/installing'
import { askBeforeClosing } from './state/leaving'
import { followSession } from './state/session'

holdBackOffer()
followWindow()
api.onSignedOut = () => live.signedOut()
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
