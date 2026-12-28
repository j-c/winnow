import { beforeEach, describe, expect, it } from 'vitest'
import { firstBelow, Place, type View } from '../src/layout/place'

/** A column with blocks of these heights under each other, 100 high itself. A name is a block. */
class Column implements View<string> {
    shape: string | null = 'wide'
    scroller: unknown = 'the column'
    height = 100
    edge = 10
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
    get length() {
        return this.heights.reduce((sum, [, height]) => sum + height, 0)
    }
    scrollTo(to: number) {
        this.scrolledTo = Math.max(0, Math.min(to, this.length - this.height))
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

    // Safari's engine gives a row its real height while it is near the screen, and may take that back before it reports the scroll.
    it('a height that changes before the scroll is reported moves nothing', async () => {
        await scroll(160)

        await change(() => {
            column.heights.unshift(['new', 120])
            column.heights[2] = ['b', 60]
        })
        expect(column.box('c')!.top).toBe(-10)
        column.heights[2] = ['b', 100]
        place.scrolled() // only tells of what Winnow has scrolled itself
        await change(() => {})

        expect(column.box('c')!.top).toBe(-10)
    })

    it('one scrolls as far as one wants, also when a height above changes in the same moment', async () => {
        await scroll(160)

        column.heights[0] = ['a', 90]
        await scroll(180) // 20 further
        await change(() => {})

        expect(column.box('c')!.top).toBe(-30)
    })

    it('many changes do not add up, although browsers round where one has scrolled to', async () => {
        await scroll(160)
        const exact = column.scrollTo.bind(column)
        column.scrollTo = (to) => exact(Math.floor(to))

        for (let n = 0; n < 20; n++) {
            await change(() => column.heights.unshift([`new ${n}`, 20.3]))
            place.scrolled()
        }

        expect(Math.abs(column.box('c')!.top - -10)).toBeLessThan(1)
    })

    it('it stays at the end when that comes nearer', async () => {
        await scroll(column.length) // 200 into e
        const { top } = column.box('e')!

        column.heights[1] = ['b', 20]
        await scroll(column.scrolledTo) // the browser cannot stay so far down, and reports that first
        await change(() => {})

        expect(column.box('e')!.top).toBe(top)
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

    it('when it is hidden while the place is still looked for, it is there afterwards', async () => {
        let finish = () => {}
        place = new Place(column, (step) => new Promise<void>((done) => (finish = () => (step(), done()))))
        await change(() => {})
        await scroll(160)

        await change(() => (column.shape = 'narrow'))
        column.shape = null
        const { box } = column
        column.box = () => ({ top: 0, bottom: 0 }) // what a browser says about something hidden
        finish()
        await change(() => {})
        column.box = box
        column.scrolledTo = 0
        await change(() => (column.shape = 'wide'))
        finish()

        expect(column.scrolledTo).toBe(160)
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

describe('scrolling away from the top is not undone', () => {
    it('by another width, as when a scroll bar appears', async () => {
        column.shape = 'less wide'
        await scroll(160) // comes before Winnow hears of the width
        await change(() => {})

        expect(column.scrolledTo).toBe(160)
        await change(() => (column.heights[0] = ['a', 90]))
        expect(column.box('c')!.top).toBe(-10)
    })

    it('but another part that scrolls begins at the top', async () => {
        column.shape = 'less wide'
        column.scroller = 'the page'
        await scroll(160) // where the page was for something else
        await change(() => {})

        expect(column.scrolledTo).toBe(0)
    })
})

describe('the field that is typed in, when the window gets lower with another shape', () => {
    beforeEach(async () => {
        column.heights.splice(3, 0, ['field', 20])
        await scroll(135) // the field is 75 below the edge
        column.field = 'field'
        place.scrolled()
    })

    it('can still be seen', async () => {
        await change(() => {
            column.shape = 'narrow'
            column.height = 60
            column.field = null // it is below the window
        })

        expect(column.box('field')).toEqual({ top: 40, bottom: 60 })
    })

    it('stays where it was when it fits', async () => {
        await change(() => {
            column.shape = 'narrow'
            column.height = 98
        })

        expect(column.box('field')!.top).toBe(75)
    })

    it('a live update does not move it, even if only a part can be seen', async () => {
        await scroll(120) // 90 below the edge, 10 of 20 can be seen
        await change(() => (column.heights[0] = ['a', 90]))

        expect(column.box('field')!.top).toBe(90)
    })
})

it('goes to a block, and as near as it can at the end', async () => {
    await place.goTo('d', 20)
    expect(column.box('d')!.top).toBe(20)
    await change(() => (column.heights[0] = ['a', 10])) // and stays there
    expect(column.box('d')!.top).toBe(20)

    column.heights.push(['last', 30])
    await place.goTo('last', 20)
    expect(column.scrolledTo).toBe(column.length - column.height)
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

/**
 * The docked player of a phone takes its height from the text and pushes it down by as much, so whatever is at the edge stays there
 * (specs/006-video-player/research.md, R5).
 */
describe('when the docked player comes or goes', () => {
    const onScreen = (name: string) => column.edge + column.box(name)!.top
    const opens = async () => {
        column.edge += 50
        column.height -= 50
        return Promise.resolve()
    }
    const closes = async () => {
        column.edge -= 50
        column.height += 50
        return Promise.resolve()
    }

    beforeEach(() => {
        column.heights = [
            ['title', 5],
            ['a', 45],
            ['picture', 60],
            ['b', 30],
            ['c', 20],
            ['d', 20],
            ['e', 40],
            ['f', 80],
            ['g', 300],
        ]
        // The picture in the text is there only while the player is not.
        const { heights } = column
        const without = heights.filter(([name]) => name !== 'picture')
        Object.defineProperty(column, 'heights', { get: () => (column.edge === 10 ? heights : without) })
    })

    it('what was pressed stays at its height on the screen', async () => {
        await scroll(100) // d is 60 below the edge

        await place.keepOnScreen('d', opens)
        expect(onScreen('d')).toBe(70)
        expect(column.box('d')!.top).toBe(10)

        await place.keepOnScreen(null, closes)
        expect(onScreen('d')).toBe(70)
    })

    it('what the player would cover stands right under it, and is not moved back when it goes', async () => {
        await scroll(110) // b is at the edge

        await place.keepOnScreen('b', opens)
        expect(column.box('b')!.top).toBe(0)
        expect(onScreen('b')).toBe(60)

        await place.keepOnScreen(null, closes)
        expect(onScreen('b')).toBe(60)
    })

    it('what is not whole at the lower end becomes so', async () => {
        await scroll(100)
        expect(column.box('e')).toEqual({ top: 80, bottom: 120 }) // of 100

        await place.keepOnScreen('e', opens)

        expect(column.box('e')).toEqual({ top: 10, bottom: 50 })
    })

    it('of what is higher than the rest of the window, one sees the beginning', async () => {
        await scroll(200)
        expect(column.box('f')!.top).toBe(20)

        await place.keepOnScreen('f', opens)

        expect(column.box('f')!.top).toBe(0)
    })

    it('when nothing was pressed, it is the first that begins in sight and is still there', async () => {
        await scroll(40) // the end of a, then the picture with its button, then b at 70

        await place.keepOnScreen(null, opens)

        expect(onScreen('b')).toBe(80)
    })

    it('at the top it stays at the top', async () => {
        await place.keepOnScreen(null, opens)
        expect(column.scrolledTo).toBe(0)

        await place.keepOnScreen(null, closes)
        expect(column.scrolledTo).toBe(0)
    })

    it('at the top it stays there too after something was pressed that did not have to move', async () => {
        await place.keepOnScreen('d', async () => {
            column.heights.push(['h', 100])
            await opens()
        })
        column.scrolledTo = 0
        await place.keepOnScreen(null, closes)
        await change(() => {}) // the picture is back, which the browser tells

        expect(column.scrolledTo).toBe(0)
    })

    it('what the browser scrolls meanwhile is not taken for the owner', async () => {
        await scroll(100)

        await place.keepOnScreen('d', async () => {
            await opens()
            await scroll(33) // as when something gets the focus
        })

        expect(onScreen('d')).toBe(70)
    })

    it('near the top, where there is no room for what is above the picture, what is below it stays', async () => {
        await place.keepOnScreen(null, opens)
        await scroll(5) // a is at the edge, and b 45 below it

        await place.keepOnScreen(null, closes)

        expect(onScreen('b')).toBe(105)
        expect(column.scrolledTo).toBe(15)
    })

    it('nothing is scrolled when it leads to another page', async () => {
        await scroll(100)

        await place.keepOnScreen(null, async () => void (column.shape = null))

        expect(column.scrolledTo).toBe(100)
    })

    it('in the middle of something higher than the window it goes on with the same line', async () => {
        await scroll(400)
        expect(column.box('g')!.top).toBe(-100)

        await place.keepOnScreen(null, opens)
        await change(() => {}) // the picture is away, which the browser tells

        expect(column.box('g')!.top).toBe(-100)
    })

    it('it is the place from then on', async () => {
        await scroll(100)
        await place.keepOnScreen('d', opens)

        await change(() => column.heights.unshift(['new', 33]))

        expect(place.current).toBe('d')
        expect(column.box('d')!.top).toBe(10)
    })

    it('nothing happens when the text has gone with it', async () => {
        await scroll(100)

        await place.keepOnScreen(null, async () => void (column.box = () => null))

        expect(column.scrolledTo).toBe(100)
    })
})
