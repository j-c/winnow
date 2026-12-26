import { describe, expect, it } from 'vitest'
import { howMany, rowsOf } from '../src/gist/tags'
import type { Layout } from '../src/layout/layout'

/** Answers whether so many tags fit, and remembers what it was asked. */
function line(room: number) {
    const asked: number[] = []
    const fits = (count: number) => {
        asked.push(count)
        return Promise.resolve(count <= room)
    }
    return { asked, fits }
}

describe('how many tags the closed line shows', () => {
    it.each<[Layout, number]>([
        ['phone', 3],
        ['tablet', 3],
        ['desktop', 4],
        ['wide', 5],
    ])('on a %s at most %i', async (layout, most) => {
        const { fits } = line(9)

        expect(await howMany(5, layout, fits)).toEqual({ shown: most, isTight: false })
        expect(await howMany(2, layout, fits)).toEqual({ shown: 2, isTight: false })
    })

    it('one fewer until they fit', async () => {
        const { asked, fits } = line(2)

        expect(await howMany(5, 'desktop', fits)).toEqual({ shown: 2, isTight: false })
        expect(asked).toEqual([4, 3, 2])
    })

    it('one always, and it is cut when not even that one fits', async () => {
        expect(await howMany(5, 'phone', line(1).fits)).toEqual({ shown: 1, isTight: false })
        expect(await howMany(5, 'phone', line(0).fits)).toEqual({ shown: 1, isTight: true })
        expect(await howMany(1, 'phone', line(0).fits)).toEqual({ shown: 1, isTight: true })
    })

    it('none without tags', async () => {
        const { asked, fits } = line(0)

        expect(await howMany(0, 'phone', fits)).toEqual({ shown: 0, isTight: false })
        expect(asked).toEqual([])
    })
})

it('a row begins where something stands no further to the right than what is before it', () => {
    expect(rowsOf([])).toBe(0)
    expect(rowsOf([0])).toBe(1)
    expect(rowsOf([0, 70, 140])).toBe(1)
    expect(rowsOf([0, 70, 0, 90])).toBe(2)
    expect(rowsOf([0, 0, 0])).toBe(3)
})
