import { describe, expect, it } from 'vitest'
import { layoutOf } from '../src/layout/layout'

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
