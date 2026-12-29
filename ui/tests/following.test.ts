import { describe, expect, it } from 'vitest'
import type { Phase } from '../src/player/playback'
import { currentOf } from '../src/gist/following'
import { toRead } from '../src/gist/moment'

const point = (startSeconds: number) => ({ startSeconds, text: `at ${startSeconds}` }) as never
const part = (startSeconds: number, worthJumpingTo: boolean) =>
    ({ startSeconds, what: `at ${startSeconds}`, worthJumpingTo }) as never

const entries = [10, 60, 60, 95].map((startSeconds) => ({ startSeconds }))
const at = (time: number | null, phase: Phase = 'playing', among: { startSeconds: number }[] = entries) =>
    currentOf(among, { phase, time })

describe('the current entry', () => {
    it('is the last one whose time has passed', () => {
        expect([at(10), at(40), at(95), at(4000)]).toEqual([0, 0, 3, 3])
    })

    it('is none before the first one', () => expect([at(0), at(9.4)]).toEqual([-1, -1]))

    it('may come half a second early, because a player can stop just before the time that was asked for', () => {
        expect([at(94.4), at(94.5), at(94.9)]).toEqual([2, 3, 3])
    })

    it('is the last one of two with the same time', () => expect(at(61)).toBe(2))

    it('is the same while it is paused', () => expect(at(40, 'paused')).toBe(0))

    it('is none as long as nobody knows where the video is', () => {
        expect([at(null), at(null, 'starting')]).toEqual([-1, -1])
    })

    it.each<Phase>(['closed', 'refused', 'failed'])('is none when it is %s, wherever it was', (phase) => {
        expect(at(95, phase)).toBe(-1)
    })

    it('is none where there are none', () => expect(at(40, 'playing', [])).toBe(-1))

    it('can be a marked part of what watching adds, like any key point', () => {
        const gist = { keyPoints: [point(0), point(100)], additions: [part(30, false), part(50, true)] }

        const now = toRead(gist)[at(55, 'playing', toRead(gist))]

        expect(now).toMatchObject({ what: 'at 50' })
    })

    it('is found by its time among the entries of a new gist', () => {
        const [old, anew] = [
            [0, 50, 100],
            [0, 20, 40, 60, 100],
        ].map((all) => all.map((startSeconds) => ({ startSeconds })))

        expect([at(70, 'playing', old), at(70, 'playing', anew)]).toEqual([1, 3])
    })
})

describe('the current entry while only the marked points play', () => {
    const during = (time: number, part: { start: number; end: number | null } | null) =>
        currentOf(entries, { phase: 'playing', time, part })

    it('is never one that begins at the end of the part or after it, however late the video leaves it', () => {
        const part = { start: 10, end: 60 }
        expect([during(59.4, part), during(59.5, part), during(60, part), during(60.9, part)]).toEqual([0, 0, 0, 0])
        expect(during(60, null)).toBe(2) // as for the whole video
    })

    it('is that of the part from half a second before its beginning on', () => {
        expect(during(94.5, { start: 95, end: null })).toBe(3)
    })

    it('can change within a part without an end', () => {
        expect([during(12, { start: 10, end: null }), during(96, { start: 10, end: null })]).toEqual([0, 3])
    })
})

describe('the current line of the transcript', () => {
    /** Two of them in one second, and a pause of the captions, for example during music. */
    const lines = [4.2, 7.1, 7.8, 12, 60].map((startSeconds) => ({ startSeconds }))
    const lineAt = (time: number, phase: Phase = 'playing') => currentOf(lines, { phase, time })

    it('is none before the first one', () => expect([lineAt(0), lineAt(3.6)]).toEqual([-1, -1]))

    it('is the last one whose time has passed, half a second early at most', () => {
        expect([lineAt(3.7), lineAt(6.5), lineAt(7.1), lineAt(7.3), lineAt(11.4), lineAt(11.5)]).toEqual([
            0, 0, 1, 2, 2, 3,
        ])
    })

    it('stays the last one that was spoken while the captions pause, and while the video does', () => {
        expect([lineAt(59), lineAt(59, 'paused')]).toEqual([3, 3])
    })
})
