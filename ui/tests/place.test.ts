import { beforeEach, describe, expect, it } from 'vitest'
import { firstBelow, Place, type View } from '../src/layout/place'

/** A column with blocks of these heights under each other, 100 high itself. A name is a block. */
class Column implements View<string> {
    shape: string | null = 'wide'
    scrolledTo = 0
    field: string | null = null
    constructor(public heights: [name: string, height: number][]) {}

    blocks = () => this.heights.map(([name]) => name)
    box(name: string) {
        let top = -this.scrolledTo
        for (const [n, height] of this.heights) {
            if (n === name) return { top, bottom: top + height }
            top += height
        }
        return null
    }
    get height() {
        return this.heights.reduce((sum, [, height]) => sum + height, 0)
    }
    scrollTo(to: number) {
        this.scrolledTo = Math.max(0, Math.min(to, this.height - 100))
    }
}

let column: Column
let place: Place<string>

/** In one go what the browser does over some frames. */
const atOnce = (step: () => boolean) => {
    for (let n = 0; n < 20 && !step(); n++);
    return Promise.resolve()
}
async function scroll(to: number) {
    column.scrollTo(to)
    place.scrolled()
    await Promise.resolve()
}
async function change(update: () => void) {
    update()
    place.resized()
    await Promise.resolve()
    await Promise.resolve()
}

beforeEach(async () => {
    column = new Column([
        ['a', 50],
        ['b', 100],
        ['c', 60],
        ['d', 200],
        ['e', 300],
    ])
    place = new Place(column, atOnce)
    await change(() => {})
})

it('the block that is being read is the first one that ends below the edge', () => {
    const bottoms = [10, 20, 30, 40, 50]
    const at = (edge: number) => firstBelow(bottoms.length, (n) => bottoms[n]!, edge)

    expect([at(0), at(10), at(11), at(39), at(50), at(99)]).toEqual([0, 1, 1, 3, 5, 5])
})

describe('while something is read', () => {
    it('nothing above moves it, whether it grows, shrinks, comes or goes', async () => {
        await scroll(160) // 10 into c

        await change(() => (column.heights[0] = ['a', 90]))
        expect(column.box('c')!.top).toBe(-10)
        await change(() => (column.heights[1] = ['b', 20]))
        expect(column.box('c')!.top).toBe(-10)
        await change(() => column.heights.unshift(['new', 72]))
        expect(column.box('c')!.top).toBe(-10)
        await change(() => column.heights.shift())
        expect(column.box('c')!.top).toBe(-10)
    })

    it('what comes below changes nothing', async () => {
        await scroll(160)
        await change(() => column.heights.push(['older', 500]))

        expect(column.scrolledTo).toBe(160)
    })

    it('the field that is typed in counts more than the block at the edge', async () => {
        await scroll(160)
        column.field = 'd'
        place.scrolled()
        await change(() => (column.heights[2] = ['c', 90]))

        expect(column.box('d')!.top).toBe(50)
    })
})

it('at the top one sees what comes in there', async () => {
    await change(() => column.heights.unshift(['new', 72]))

    expect(column.scrolledTo).toBe(0)
})

describe('another shape', () => {
    it('keeps the block that is being read', async () => {
        await scroll(160)

        await change(() => {
            column.shape = 'narrow'
            column.heights = column.heights.map(([name, height]) => [name, height * 2])
        })

        expect(column.box('c')!.top).toBe(-10)
    })

    it('a scroll that the browser reports before that belongs to the old one', async () => {
        await scroll(160)

        column.shape = 'narrow'
        column.heights = column.heights.map(([name, height]) => [name, height * 2])
        await scroll(0) // the browser lost the place, and tells about it first
        await change(() => {})

        expect(column.box('c')!.top).toBe(-10)
    })

    it('when it was hidden, it is where it was, also after the browser has scrolled elsewhere', async () => {
        await scroll(300)

        await change(() => (column.shape = null))
        await scroll(0)
        await change(() => (column.shape = 'wide'))

        expect(column.scrolledTo).toBe(300)
    })

    it('goes to about the same height when the block is not there any more', async () => {
        await scroll(160)

        await change(() => {
            column.shape = 'narrow'
            column.heights = column.heights.filter(([name]) => name !== 'c')
        })

        expect(column.scrolledTo).toBe(160)
    })
})

it('goes to a block, and as near as it can at the end', async () => {
    await place.goTo('d', 20)
    expect(column.box('d')!.top).toBe(20)
    await change(() => (column.heights[0] = ['a', 10])) // and stays there
    expect(column.box('d')!.top).toBe(20)

    column.heights.push(['last', 30])
    await place.goTo('last', 20)
    expect(column.scrolledTo).toBe(column.height - 100)
})

it('starts at the top, wherever the browser was before', async () => {
    column.scrolledTo = 300
    place = new Place(column, atOnce)
    await change(() => {})

    expect(column.scrolledTo).toBe(0)
})

it('scrolling right after it opened is not undone', async () => {
    let nextFrame = () => {}
    const frameByFrame = (step: () => boolean) =>
        new Promise<void>((done) => {
            step()
            nextFrame = () => {
                step()
                done()
            }
        })
    place = new Place(column, frameByFrame)
    await change(() => {})

    await scroll(160)
    nextFrame()
    await Promise.resolve()

    expect(column.scrolledTo).toBe(160)
    await change(() => (column.heights[0] = ['a', 90]))
    expect(column.box('c')!.top).toBe(-10)
})
