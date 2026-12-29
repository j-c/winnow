import { describe, expect, it } from 'vitest'
import type { Gist } from '../src/api/types'
import { inWords, lengthOf, type Part, partAt, partsOf, startNear } from '../src/player/marked'

type Entry = [startSeconds: number, isMarked?: 'marked']
const gist = (keyPoints: Entry[], substance: Entry[] = [], filler: number[] = []) =>
    ({
        keyPoints: keyPoints.map(([startSeconds, mark]) => ({ startSeconds, worthJumpingTo: mark !== undefined })),
        additions: [
            ...substance.map(([startSeconds, mark]) => ({
                startSeconds,
                kind: 'substance',
                worthJumpingTo: mark !== undefined,
            })),
            ...filler.map((startSeconds) => ({ startSeconds, kind: 'filler', worthJumpingTo: false })),
        ],
    }) as unknown as Pick<Gist, 'keyPoints' | 'additions'>

describe('the marked parts of a gist', () => {
    it('are none without a mark', () => expect(partsOf(gist([[0], [60]], [[30]], [90]))).toEqual([]))

    it('begin at key points and at what watching adds alike, in the order of the video', () => {
        expect(
            partsOf(
                gist(
                    [[0], [200, 'marked'], [400]],
                    [
                        [300, 'marked'],
                        [100, 'marked'],
                    ],
                ),
            ),
        ).toEqual([
            { start: 100, end: 200 },
            { start: 200, end: 300 },
            { start: 300, end: 400 },
        ])
    })

    it('end where filler begins, when that comes before the next entry', () => {
        expect(partsOf(gist([[60, 'marked'], [200]], [], [20, 90, 150]))).toEqual([{ start: 60, end: 90 }])
        expect(partsOf(gist([[60, 'marked'], [200]], [], [60, 250]))).toEqual([{ start: 60, end: 200 }])
    })

    it('are not ended by substance that is not marked', () => {
        expect(partsOf(gist([[60, 'marked'], [200]], [[90], [120]]))).toEqual([{ start: 60, end: 200 }])
    })

    it('are one where two marks have the same time', () => {
        expect(partsOf(gist([[60, 'marked'], [200]], [[60, 'marked']]))).toEqual([{ start: 60, end: 200 }])
    })

    it('have no end when nothing comes after them', () => {
        expect(partsOf(gist([[0], [200, 'marked']], [[230]], [150]))).toEqual([{ start: 200, end: null }])
    })

    it('are found in a gist from before Winnow listed what watching adds', () => {
        const old = { ...gist([[0, 'marked'], [200]]), additions: null } as unknown as Gist
        expect(partsOf(old)).toEqual([{ start: 0, end: 200 }])
    })
})

describe('the part at a time', () => {
    const parts: Part[] = [
        { start: 100, end: 130 },
        { start: 200, end: 230 },
        { start: 230, end: null },
    ]
    const at = (time: number) => partAt(parts, time)

    it('is the one that the time lies in, or none', () => {
        expect([at(50), at(100), at(129.9), at(150), at(215)]).toEqual([-1, 0, 0, -1, 1])
    })

    it('may come half a second early, because a player can stop just before the time that was asked for', () => {
        expect([at(99.4), at(99.5), at(99.9)]).toEqual([-1, 0, 0])
    })

    it('is over at its very end', () => expect(at(130)).toBe(-1))

    it('is the next one where two touch, also half a second early', () => {
        expect([at(229.4), at(229.5), at(230)]).toEqual([1, 2, 2])
    })

    it('without an end goes on to the end of the video', () => expect(at(5000)).toBe(2))

    it('is none where there are none', () => expect(partAt([], 60)).toBe(-1))
})

describe('how long all parts take', () => {
    const [ends, isLast]: Part[] = [
        { start: 100, end: 130 },
        { start: 500, end: null },
    ]

    it('is their sum, with the end of the video for the last one', () => {
        expect(lengthOf([ends!], null)).toBe(30)
        expect(lengthOf([ends!, isLast!], 600)).toBe(130)
    })

    it.each([null, undefined])('is unknown when it takes the length of the video and that is %s', (length) => {
        expect(lengthOf([ends!, isLast!], length)).toBeNull()
    })

    it('is never less than nothing, also when a video is shorter than its gist says', () => {
        expect(lengthOf([ends!, isLast!], 400)).toBe(30)
    })

    it.each([
        [0, 'under 1 min'],
        [59, 'under 1 min'],
        [60, '1 min'],
        [89, '1 min'],
        [90, '2 min'],
        [230, '4 min'],
        [3600, '60 min'],
    ])('%d seconds are "%s"', (seconds, words) => expect(inWords(seconds)).toBe(words))
})

describe('where a press on the strip plays from', () => {
    const at = (...seconds: number[]) => seconds.map((startSeconds) => ({ startSeconds }))
    const entries = at(10, 100, 200, 400)
    const parts: Part[] = [
        { start: 100, end: 190 },
        { start: 400, end: null },
    ]

    it.each([
        ['at the beginning of a marked part', 100, 100],
        ['in its middle', 150, 100],
        ['just before its end, where the next entry is nearer', 189.9, 100],
        ['just after its end', 190, 200],
        ['in the one that ends with the video', 599, 400],
        ['before the first entry', 0, 10],
        ['nearer to the one before', 290, 200],
        ['nearer to the one after, though it is marked', 310, 400],
        ['nearer to the marked one before it', 60, 100],
    ])('%s', (_, time, from) => {
        expect(startNear(parts, entries, time)).toBe(from)
    })

    it('after the last entry, and with two at the same time', () => {
        expect(startNear([], at(10, 300, 300), 590)).toBe(300)
    })
})
