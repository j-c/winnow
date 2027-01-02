import { type Component, defineComponent, h } from 'vue'
import GroupPage from './GroupPage.vue'
import { groups, type SettingsGroup } from './groups'

/*
 * The page of each group (spec 010). A group that is kept gets a page of its own name, because a KeepAlive tells pages apart only by the name
 * of their component (SettingsFrame.vue).
 */

const nameOf = (group: SettingsGroup) => `Kept-${group.id}`

export const keptNames: string[] = groups.filter((group) => group.kept).map(nameOf)

export function pageOf(group: SettingsGroup): Component {
    if (!group.kept) return GroupPage
    return defineComponent({ name: nameOf(group), setup: () => () => h(GroupPage, { group: group.id }) })
}
