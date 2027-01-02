import { describe, expect, it, vi } from 'vitest'
import { addressOf, firstGroup, groupOf, groups, routeNameOf } from '../src/settings/groups'
import { keptNames, pageOf } from '../src/settings/pages'

// The sections themselves are tested in browsers. Here they only have to be there.
vi.mock('../src/settings/SystemSettings.vue', () => ({ default: { name: 'SystemSettings' } }))
vi.mock('../src/settings/RatingsSettings.vue', () => ({ default: { name: 'RatingsSettings' } }))
vi.mock('../src/settings/IntegrationsSettings.vue', () => ({ default: { name: 'IntegrationsSettings' } }))
vi.mock('../src/settings/GroupPage.vue', () => ({ default: { name: 'GroupPage' } }))

/** The list of the groups of the settings (spec 010, contracts/settings.md), from which their addresses and their list follow. */
describe('the groups of the settings', () => {
    it('are System, Ratings and Integrations, in this order', () => {
        expect(groups.map((group) => group.title)).toEqual(['System', 'Ratings', 'Integrations'])
        expect(firstGroup.id).toBe('system')
    })

    it('each have an address and a route of their own that need no escaping', () => {
        for (const group of groups) expect(group.id).toMatch(/^[a-z][a-z-]*$/)
        expect(new Set(groups.map((group) => group.id)).size).toBe(groups.length)
        expect(groups.map(addressOf)).toEqual(['/settings/system', '/settings/ratings', '/settings/integrations'])
        expect(groups.map(routeNameOf)).toEqual(['settings-system', 'settings-ratings', 'settings-integrations'])
    })

    it('each have a name of their own, a line on what is in them, and their sections', () => {
        expect(new Set(groups.map((group) => group.title)).size).toBe(groups.length)
        for (const group of groups) {
            expect(group.title.trim()).not.toBe('')
            expect(group.summary.trim()).not.toBe('')
            expect(group.summary).not.toMatch(/\.$/) // a line in a list, not a sentence
            expect(group.content).toBeTruthy()
        }
    })

    it('are found by their address, and no other', () => {
        expect(groupOf('integrations')?.title).toBe('Integrations')
        expect(groupOf('nothing')).toBeUndefined()
        expect(groupOf('')).toBeUndefined()
    })

    it('keep only the ratings aside while another page is open, with a page of a name of its own', () => {
        expect(keptNames).toEqual(['Kept-ratings'])
        const [system, ratings] = groups
        expect(pageOf(system!)).toEqual({ name: 'GroupPage' })
        expect((pageOf(ratings!) as { name?: string }).name).toBe('Kept-ratings')
    })
})
