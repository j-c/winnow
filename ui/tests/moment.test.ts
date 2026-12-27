import { describe, expect, it } from 'vitest'
import type { Addition, KeyPoint } from '../src/api/types'
import { toRead } from '../src/gist/moment'

const point = (startSeconds: number): KeyPoint => ({
    text: `point ${startSeconds}`,
    startSeconds,
    videoUrl: '',
    worthJumpingTo: false,
})
const part = (startSeconds: number, worthJumpingTo: boolean): Addition => ({
    what: `part ${startSeconds}`,
    startSeconds,
    videoUrl: '',
    kind: 'substance',
    worthJumpingTo,
})
const texts = (...given: Parameters<typeof toRead>) =>
    toRead(...given).map((entry) => ('text' in entry ? entry.text : entry.what))

describe('what stands among the key points', () => {
    it('is what the suggestion marks of the rest of the video, in the order of the video', () => {
        const additions = [part(50, true), part(100, true), part(150, false), part(300, true)]
        expect(texts({ keyPoints: [point(0), point(100), point(200)], additions })).toEqual([
            'point 0',
            'part 50',
            'point 100',
            'part 100',
            'point 200',
            'part 300',
        ])
    })

    it.each([[[]], [null], [undefined], [[part(50, false)]]])('is nothing else otherwise', (additions) => {
        expect(texts({ keyPoints: [point(0), point(100)], additions })).toEqual(['point 0', 'point 100'])
    })
})
