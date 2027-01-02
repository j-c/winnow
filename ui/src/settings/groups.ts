import type { Component } from 'vue'
import IntegrationsSettings from './IntegrationsSettings.vue'
import RatingsSettings from './RatingsSettings.vue'
import SystemSettings from './SystemSettings.vue'

/**
 * The groups of the settings, in the order of their list (spec 010, contracts/ui.md). A new group is a component with its sections and one
 * entry here; its address, its place in the list, its heading and its title follow from the entry. How a new setting is added:
 * specs/010-settings-redesign/contracts/settings.md.
 */
export interface SettingsGroup {
    /** The last part of its address, `/settings/{id}`. It may be bookmarked, so it never changes once released. */
    readonly id: string
    /** Its name in the list and its tab, its heading, and the title of the browser's tab. */
    readonly title: string
    /** One line under the title in the list on a phone: what one finds there. */
    readonly summary: string
    /** The sections, each with a heading of level 2. */
    readonly content: Component
    /** Stays as it was while another page is open, so that one comes back to the same place, as to a long list. */
    readonly kept?: boolean
}

export const groups: readonly SettingsGroup[] = [
    {
        id: 'system',
        title: 'System',
        summary: 'Your taste, whether it helps, and the export',
        content: SystemSettings,
    },
    {
        id: 'ratings',
        title: 'Ratings',
        summary: 'Everything you rated, to correct or remove',
        content: RatingsSettings,
        kept: true,
    },
    {
        id: 'integrations',
        title: 'Integrations',
        summary: 'Adding videos from Edge, Chrome and the share menu of Android',
        content: IntegrationsSettings,
    },
]

/** The group that a large screen shows first, where a phone lists them all. */
export const firstGroup = groups[0]!

export const groupOf = (id: string): SettingsGroup | undefined => groups.find((group) => group.id === id)

export const addressOf = (group: Pick<SettingsGroup, 'id'>): string => `/settings/${group.id}`

/** The name of the route of a group, which its page checks to know whether it is the one that is open. */
export const routeNameOf = (group: Pick<SettingsGroup, 'id'>): string => `settings-${group.id}`
