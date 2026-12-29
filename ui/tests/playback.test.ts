import { describe, expect, it } from 'vitest'
import { canHavePlayedTo, closed, jumped, opened, type Phase, type Playback, told } from '../src/player/playback'
import type { News, State } from '../src/player/youtube'

/** Plays through what a player says. Each step is the time that has passed, in seconds, and what comes then. */
function after(start: Playback, steps: [passed: number, news: News][], from = 0): { playback: Playback; now: number } {
    let [playback, now] = [start, from]
    for (const [passed, news] of steps) playback = told(playback, news, (now += passed))
    return { playback, now }
}
/** What comes while the video plays, four times in a second. */
const runs = (from: number, seconds: number, speed = 1): [number, News][] =>
    Array.from({ length: seconds * 4 }, (_, n) => [0.25, { time: from + (n + 1) * 0.25 * speed }])

const starts = (at: number): [number, News][] => [
    [1.5, { state: 'new', time: 0 }],
    [0.1, { state: 'loading', time: at }],
    [0.5, { state: 'playing', time: at }],
]
const playingFrom = (at: number, seconds = 1) => after(opened(at), [...starts(at), ...runs(at, seconds)])

describe('the phases', () => {
    const inPhase: Record<Phase, Playback> = {
        closed,
        starting: opened(60),
        playing: playingFrom(60).playback,
        paused: told(playingFrom(60).playback, { state: 'paused' }, 4),
        refused: told(opened(60), { problem: 'refused' }, 1),
        failed: told(opened(60), { problem: 'failed' }, 1),
    }
    const phases = Object.keys(inPhase) as Phase[]

    it('are what they are called', () => {
        for (const phase of phases) expect(inPhase[phase].phase).toBe(phase)
    })

    it.each<[from: Phase, News, to: Phase]>([
        ['starting', { state: 'playing' }, 'playing'],
        ['paused', { state: 'playing' }, 'playing'],
        ['playing', { state: 'paused' }, 'paused'],
        ['playing', { state: 'loading' }, 'playing'],
        ['paused', { state: 'loading' }, 'paused'],
        ['starting', { state: 'paused' }, 'starting'], // said on the way from one video to another
        ['starting', { state: 'loading' }, 'starting'],
        ['starting', { state: 'ended' }, 'closed'],
        ['playing', { state: 'ended' }, 'closed'],
        ['paused', { state: 'ended' }, 'closed'],
        ['starting', { problem: 'refused' }, 'refused'],
        ['playing', { problem: 'refused' }, 'refused'],
        ['paused', { problem: 'refused' }, 'refused'],
        ['starting', { problem: 'failed' }, 'failed'],
        ['playing', { problem: 'failed' }, 'failed'],
        ['paused', { problem: 'failed' }, 'failed'],
    ])('%s, %j: %s', (from, news, to) => expect(told(inPhase[from], news, 5).phase).toBe(to))

    it.each(['closed', 'refused', 'failed'] as const)('%s stays, whatever the player still says', (phase) => {
        for (const news of [{ state: 'playing', time: 3 }, { state: 'ended' }, { problem: 'failed' }] as News[]) {
            expect(told(inPhase[phase], news, 5)).toBe(inPhase[phase])
        }
    })

    it('a paused video stays paused, however long the player says nothing', () => {
        expect(told(inPhase.paused, {}, 3600)).toMatchObject({ phase: 'paused', time: 61 })
    })

    it('another time neither starts it anew nor says that it plays already', () => {
        expect(jumped(inPhase.starting, 70, 5)).toMatchObject({ phase: 'starting', time: null, askedFor: 70 })
        expect(jumped(inPhase.playing, 70, 5)).toMatchObject({ phase: 'playing', time: 70, askedFor: 70 })
        expect(jumped(inPhase.paused, 70, 5)).toMatchObject({ phase: 'paused', time: 70, askedFor: 70 })
    })
})

describe('the time', () => {
    it('is not known until the video goes on', () => {
        const { playback, now } = after(opened(95), starts(95))
        expect(playback).toMatchObject({ phase: 'playing', time: null, askedFor: 95 })

        // As an advertisement might do: it says that it plays, and nothing goes on.
        const still = after(
            playback,
            [
                [0.3, { time: 95 }],
                [5, { time: 95 }],
            ],
            now,
        )
        expect(still.playback.time).toBeNull()

        expect(after(still.playback, [[0.25, { time: 95.25 }]], still.now).playback.time).toBe(95.25)
    })

    it('is that of the player from then on, also after its own controls', () => {
        const { playback, now } = playingFrom(95)
        expect(playback.time).toBe(96)

        const moved = after(
            playback,
            [
                [0.1, { state: 'loading', time: 300 }],
                [0.2, { state: 'playing', time: 300 }],
            ],
            now,
        )
        expect(moved.playback.time).toBe(300)
        const back = after(
            moved.playback,
            [
                [1, { state: 'paused' }],
                [1, { time: 20 }],
            ],
            moved.now,
        )
        expect(back.playback).toMatchObject({ phase: 'paused', time: 20 })
    })

    it('is what was asked for after a jump, although the player still says the old one', () => {
        const { playback, now } = playingFrom(33)

        const jump = jumped(playback, 70, now)
        expect(jump.time).toBe(70)
        const late = after(jump, [[0.02, { time: 34.35 }]], now)
        expect(late.playback.time).toBe(70)
        const there = after(
            late.playback,
            [
                [0.05, { state: 'loading', time: 70 }],
                [0.5, { state: 'playing', time: 70 }],
                [0.25, { time: 70.25 }],
            ],
            late.now,
        )
        expect(there.playback.time).toBe(70.25)
        expect(after(there.playback, [[0.25, { time: 12 }]], there.now).playback.time).toBe(12) // it was there, so this counts again
    })

    it('is what was asked for also after a small step back', () => {
        const { playback, now } = playingFrom(33)

        expect(after(jumped(playback, 30, now), [[0.02, { time: 34.35 }]], now).playback.time).toBe(30)
    })

    it('is that of the player again when it did not get there in 3 seconds', () => {
        const { playback, now } = playingFrom(33)
        const jump = jumped(playback, 70, now)

        expect(after(jump, [[2.9, { time: 37 }]], now).playback.time).toBe(70)
        expect(after(jump, [[3.1, { time: 37 }]], now).playback.time).toBe(37)
    })
})

describe('what counts as playback', () => {
    const played = (start: Playback, steps: [number, News][], from: number) =>
        after(start, steps, from).playback.playedSeconds - start.playedSeconds

    it('is the time in which the video goes on', () => {
        expect(opened(10).playedSeconds).toBe(0)
        expect(playingFrom(10, 5).playback.playedSeconds).toBeCloseTo(5, 5)
    })

    it('is none of the time before it plays', () => {
        expect(after(opened(10), [...starts(10), [8, {}]]).playback.playedSeconds).toBe(0)
    })

    it.each<[string, State]>([
        ['a pause', 'paused'],
        ['loading', 'loading'],
    ])('is not %s', (_, state) => {
        const { playback, now } = playingFrom(10)
        const steps: [number, News][] = [
            [0.1, { state, time: 11 }],
            [20, { state: 'playing', time: 11 }],
            [0.25, { time: 11.25 }],
        ]
        expect(played(playback, steps, now)).toBeCloseTo(0.25, 5)
    })

    it.each([
        ['forwards', 71],
        ['backwards', 2],
    ])('is not a jump %s', (_, to) => {
        const { playback, now } = playingFrom(10)
        expect(
            played(
                playback,
                [
                    [0.25, { time: to }],
                    [0.25, { time: to + 0.25 }],
                ],
                now,
            ),
        ).toBeCloseTo(0.25, 5)
        expect(
            played(
                jumped(playback, to, now),
                [
                    [0.25, { time: to }],
                    [0.25, { time: to + 0.25 }],
                ],
                now,
            ),
        ).toBeCloseTo(0.25, 5)
    })

    it('is not the time in which it stands still while it says that it plays', () => {
        const { playback, now } = playingFrom(10)
        const still = Array.from({ length: 60 }, (): [number, News] => [0.5, { time: 11 }])
        expect(played(playback, still, now)).toBe(0)
    })

    it.each([2, 0.5])('is measured with the clock at speed %d', (speed) => {
        const { playback, now } = playingFrom(10)
        expect(played(playback, [[0, { speed }], ...runs(11, 4, speed)], now)).toBeCloseTo(4, 5)
    })

    it('goes on after a long silence, as when the page was in the background', () => {
        const { playback, now } = playingFrom(10)
        expect(played(playback, [[60, { time: 71 }]], now)).toBeCloseTo(60, 5)
    })

    it('is never more than what the clock has seen', () => {
        const { playback, now } = playingFrom(10)
        expect(played(playback, [[0.1, { time: 11.5 }]], now)).toBeCloseTo(0.1, 5)
    })
})

describe('the owner has moved the video', () => {
    const isMoved = (steps: [number, News][], start = playingFrom(100)) =>
        after(start.playback, steps, start.now).playback.isMoved

    it.each<[string, number, boolean]>([
        ['back', 95, true],
        ['ahead', 130, true],
        ['back by less than half a second', 100.6, false],
        ['ahead by less than half a second more than has passed', 101.7, false],
        ['on as it plays', 101.25, false],
        ['nowhere: it stands still', 101, false],
    ])('%s', (_, time, is) => expect(isMoved([[0.25, { time }]])).toBe(is)) // it was at 101

    it('not when the player says it late, as in the background, and it has only played on', () => {
        expect(isMoved([[5, { time: 106 }]])).toBe(false)
        expect(isMoved([[5, { time: 107 }]])).toBe(true)
    })

    it('when it was paused meanwhile, for no time passes in the video then', () => {
        const paused: [number, News] = [0.1, { state: 'paused', time: 101 }]
        expect(isMoved([paused, [5, { time: 101.4 }]])).toBe(false)
        expect(isMoved([paused, [5, { time: 106 }]])).toBe(true)
        expect(isMoved([paused, [60, { state: 'playing', time: 101 }]])).toBe(false)
    })

    it('further at double speed, for so far it plays by itself', () => {
        const fast: [number, News] = [0, { speed: 2 }]
        expect(isMoved([fast, [1, { time: 103 }]])).toBe(false)
        expect(isMoved([fast, [1, { time: 103.6 }]])).toBe(true)
    })

    it('never while the player is on its way to where Winnow has sent it, nor when it gets there', () => {
        const start = playingFrom(100)
        const sent = { playback: jumped(start.playback, 300, start.now), now: start.now }
        expect(isMoved([[0.1, { time: 101.1 }]], sent)).toBe(false)
        expect(isMoved([[0.1, { time: 101.1 }], [0.2, { time: 300 }]], sent)).toBe(false) // prettier-ignore
        expect(isMoved([[5, { time: 106 }]], sent)).toBe(false) // it takes longer than Winnow waits
        expect(isMoved([[0.2, { time: 300 }], [0.25, { time: 101 }]], sent)).toBe(true) // prettier-ignore
    })

    it('only as long as nothing else is said', () => {
        expect(isMoved([[0.25, { time: 130 }], [0.1, { state: 'paused' }]])).toBe(false) // prettier-ignore
    })
})

describe('where the video can have come to by playing', () => {
    it('is from where it was sent to as far as has passed since', () => {
        const { playback } = playingFrom(200)
        expect([199.4, 199.5, 205, 205.5, 205.6].map((time) => canHavePlayedTo(playback, time, 5))).toEqual([
            false,
            true,
            true,
            true,
            false,
        ])
        expect(canHavePlayedTo({ ...playback, speed: 2 }, 210, 5)).toBe(true)
    })
})
