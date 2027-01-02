import type { Component } from 'vue'
import AddingVideos from './AddingVideos.vue'
import TasteSettings from './TasteSettings.vue'

/**
 * The groups of the settings, in the order of their list (spec 010, contracts/ui.md). A new group is a component with its sections and one
 * entry here; its address, its place in the list, its heading and its title follow from the entry. How a new setting is added:
 * specs/010-settings-redesign/contracts/settings.md.
 */
export interface SettingsGroup {
    /** The last part of its address, `/settings/{id}`. It may be bookmarked, so it never changes once released. */
    readonly id: string
    /** Its name in the list, its heading, and the title of its tab. */
    readonly title: string
    /** One line under the title in the list on a phone: what one finds there. */
    readonly summary: string
    /** The sections, each with a heading of level 2. */
    readonly content: Component
}

export const groups: readonly SettingsGroup[] = [
    {
        id: 'taste',
        title: 'Your taste',
        summary: 'Your description, your ratings, and whether they help',
        content: TasteSettings,
    },
    {
        id: 'adding',
        title: 'Adding videos',
        summary: 'The button for Edge and Chrome, and the share menu of Android',
        content: AddingVideos,
    },
]

/** The group that a large screen shows first, where a phone lists them all. */
export const firstGroup = groups[0]!

export const groupOf = (id: string): SettingsGroup | undefined => groups.find((group) => group.id === id)

export const addressOf = (group: Pick<SettingsGroup, 'id'>): string => `/settings/${group.id}`
