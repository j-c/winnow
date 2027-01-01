import { describe, expect, it, vi } from 'vitest'
import { addressOf, firstGroup, groupOf, groups } from '../src/settings/groups'

// The sections themselves are tested in browsers. Here they only have to be there.
vi.mock('../src/settings/TasteSettings.vue', () => ({ default: { name: 'TasteSettings' } }))
vi.mock('../src/settings/AddingVideos.vue', () => ({ default: { name: 'AddingVideos' } }))

/** The list of the groups of the settings (spec 010, contracts/settings.md), from which their addresses and their list follow. */
describe('the groups of the settings', () => {
    it('start with your taste, then adding videos', () => {
        expect(groups.map((group) => group.title)).toEqual(['Your taste', 'Adding videos'])
        expect(firstGroup.id).toBe('taste')
    })

    it('each have an address of their own that needs no escaping', () => {
        for (const group of groups) expect(group.id).toMatch(/^[a-z][a-z-]*$/)
        expect(new Set(groups.map((group) => group.id)).size).toBe(groups.length)
        expect(groups.map(addressOf)).toEqual(['/settings/taste', '/settings/adding'])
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
        expect(groupOf('adding')?.title).toBe('Adding videos')
        expect(groupOf('nothing')).toBeUndefined()
        expect(groupOf('')).toBeUndefined()
    })
})
