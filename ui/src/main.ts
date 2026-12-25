import { VueQueryPlugin } from '@tanstack/vue-query'
import { createApp } from 'vue'
import { api } from './api/client'
import { live, queryClient } from './api/queries'
import App from './App.vue'
import { followWindow } from './layout/layout'
import { router } from './routes'
import { askBeforeClosing } from './state/leaving'
import { followSession } from './state/session'

followWindow()
api.onSignedOut = () => live.signedOut()
askBeforeClosing()
followSession()
live.start()
createApp(App).use(router).use(VueQueryPlugin, { queryClient }).mount('#app')
