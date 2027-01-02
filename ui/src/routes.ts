import { createRouter, createWebHistory, START_LOCATION } from 'vue-router'
import { live } from './api/queries'
import { momentOf, wantedMoment } from './gist/moment'
import { pageOpened } from './layout/announce'
import Columns from './layout/Columns.vue'
import { layout } from './layout/layout'
import NoSuchPage from './NoSuchPage.vue'
import { askBeforeLeaving } from './state/leaving'
import { addressOf, firstGroup, groups, routeNameOf } from './settings/groups'
import { pageOf } from './settings/pages'
import SettingsFrame from './settings/SettingsFrame.vue'
import SettingsHome from './settings/SettingsHome.vue'
import CheckPage from './taste/CheckPage.vue'
import RatingPage from './taste/RatingPage.vue'

/**
 * Larger screens have the groups as tabs above the open one, so they start with the first (spec 010, contracts/ui.md). The way there stays
 * in the history as it was asked for: the page that it came from is not replaced.
 */
const startOfSettings = () => (layout.value === 'phone' ? true : addressOf(firstGroup))

/** The addresses of contracts/ui.md. The library and a gist are one page, so that the list stays when a gist is chosen. */
export const router = createRouter({
    history: createWebHistory(),
    routes: [
        { path: '/', name: 'library', component: Columns },
        { path: '/items/:id', name: 'gist', component: Columns },
        {
            path: '/settings',
            component: SettingsFrame,
            children: [
                { path: '', name: 'settings', component: SettingsHome, beforeEnter: startOfSettings },
                // Only the groups that there are: any other address is no page.
                ...groups.map((group) => ({
                    path: group.id,
                    name: routeNameOf(group),
                    component: pageOf(group),
                    props: group.kept ? false : { group: group.id }, // a kept group's page knows its group
                })),
            ],
        },
        // Where the ratings were for a day before they became a group (spec 010).
        { path: '/taste/ratings', redirect: '/settings/ratings' },
        { path: '/taste/ratings/:id', name: 'rating', component: RatingPage, props: true },
        { path: '/taste/check', name: 'check', component: CheckPage },
        { path: '/:anything(.*)*', name: 'nothing', component: NoSuchPage },
    ],
})

// Winnow puts pages back to their place itself (layout/place.ts), so the browser must not do it as well.
history.scrollRestoration = 'manual'

askBeforeLeaving(router)

router.afterEach((to, from, failure) => {
    if (failure) return
    // After an update of Winnow the next page is one of the new version. Nothing is unsaved here, and the address is already the new one.
    if (live.isOutdated.value && to.path !== from.path) location.reload()
    wantedMoment.value = momentOf(to.hash)
    if (from !== START_LOCATION && to.path !== from.path) void pageOpened()
})
