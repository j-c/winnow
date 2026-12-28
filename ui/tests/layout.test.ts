import { describe, expect, it } from 'vitest'
import { layoutOf, playerPlaceOf } from '../src/layout/layout'

const desk = { width: 3840, height: 2160 }

describe('on a large screen the width of the window decides', () => {
    it.each([
        [320, 'phone'],
        [767, 'phone'],
        [768, 'tablet'],
        [1279, 'tablet'],
        [1280, 'desktop'],
        [2399, 'desktop'],
        [2400, 'wide'],
        [3440, 'wide'],
    ])('%d px: %s', (width, name) => expect(layoutOf(width, desk)).toBe(name))
})

describe('a phone stays a phone when it is turned', () => {
    it.each([
        ['a small one', 740, 360],
        ['a large one', 956, 440],
        ['a small laptop that is scaled up', 911, 512],
    ])('%s', (_, width, height) => {
        expect(layoutOf(width, { width, height })).toBe('phone')
        expect(layoutOf(height, { width: height, height: width })).toBe('phone')
    })
})

describe('a tablet does not', () => {
    it.each([
        ['upright', 820, 1180, 'tablet'],
        ['on its side', 1180, 820, 'tablet'],
        ['a small one upright', 744, 1133, 'phone'],
        ['a small one on its side', 1133, 744, 'tablet'],
        ['a large one on its side', 1376, 1032, 'desktop'],
    ])('%s', (_, width, height, name) => expect(layoutOf(width, { width, height })).toBe(name))
})

/** research R4 of spec 006 */
describe('how the player stands', () => {
    const placeIn = (width: number, height: number, screen = desk) =>
        playerPlaceOf(layoutOf(width, screen), width, height, width > height)

    it.each([
        ['tablet', 768, 900],
        ['a low tablet', 820, 300],
        ['laptop', 1440, 900],
        ['21:9', 3440, 1440],
    ])('%s: at the top of its column', (_, width, height) => expect(placeIn(width, height)).toBe('column'))

    it.each([
        ['a small phone', 360, 740],
        ['a large phone', 440, 956],
        ['the lowest window that leaves a third for the text', 360, 464],
        ['a narrow window on a large screen', 700, 900],
        ['wider than high, but too narrow for two halves', 559, 500],
        ['wide enough for two halves, but higher than wide', 570, 590],
        ['wider than high, and high enough to stand under each other', 700, 600],
    ])('%s: docked under the bar', (_, width, height) => expect(placeIn(width, height)).toBe('docked'))

    it.each([
        ['a small phone on its side', 740, 360],
        ['a large phone on its side', 956, 440],
        ['the lowest', 740, 308],
        ['the highest', 700, 599],
        ['the narrowest', 560, 400],
    ])('%s: beside the text', (_, width, height) => {
        expect(placeIn(width, height, { width, height })).toBe('beside')
    })

    it.each([
        ['too low to leave a third for the text', 360, 463],
        ['too low for a player with its row', 740, 307],
        ['400% zoom', 320, 180],
    ])('%s: above the text, and scrolls with it', (_, width, height) => {
        expect(placeIn(width, height)).toBe('above')
    })

    it('a small tablet is no phone any more when it is turned', () => {
        expect(placeIn(744, 1133, { width: 744, height: 1133 })).toBe('docked')
        expect(placeIn(1133, 744, { width: 1133, height: 744 })).toBe('column')
    })
})
