import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { Part } from '../src/player/marked'
import { type Frame, Player } from '../src/player/player'
import type { News } from '../src/player/youtube'

/** Stands in for YouTube's player, and writes down what it is told. */
class Fake implements Frame {
    static all: Fake[] = []
    readonly told: unknown[][] = []
    hasAnswered = false
    isRemoved = false
    constructor(
        video: string,
        seconds: number,
        private readonly tell: (news: News) => void,
    ) {
        this.told.push(['made', video, seconds])
        Fake.all.push(this)
    }
    play = (...what: unknown[]) => void this.told.push(['play', ...what])
    goTo = (...what: unknown[]) => void this.told.push(['goTo', ...what])
    pause = () => void this.told.push(['pause'])
    stop = () => void this.told.push(['stop'])
    focus = () => void this.told.push(['focus'])
    remove = () => void (this.isRemoved = true)

    says(news: News) {
        this.hasAnswered = true
        this.tell(news)
    }
    take = () => this.told.splice(0)
}

const one = { itemId: 'a', videoId: 'first' }
const two = { itemId: 'b', videoId: 'second' }
let player: Player
/** The gists whose videos were marked as watched, and after how many seconds that is to happen. */
let marked: string[]
let watchedAfter: number | null
const frame = () => Fake.all.at(-1)!
/** What is shown first comes a moment before the player is told. */
const soon = () => vi.advanceTimersByTimeAsync(0)

/** Goes on for some seconds, with four messages in each. */
function runs(from: number, seconds: number) {
    for (let n = 1; n <= seconds * 4; n++) {
        vi.advanceTimersByTime(250)
        frame().says({ time: from + n / 4 })
    }
}
async function playing(video = one, at = 60) {
    player.play(video, at)
    await soon()
    frame().says({ state: 'playing', time: at })
    runs(at, 1)
    frame().take()
}

beforeEach(() => {
    vi.useFakeTimers()
    Fake.all = []
    marked = []
    watchedAfter = 3
    player = new Player((...from) => new Fake(...from))
    player.watched = { after: () => watchedAfter, set: (itemId) => marked.push(itemId) }
})
afterEach(() => vi.useRealTimers())

describe('there is one player', () => {
    it('and none before the first press', async () => {
        player.pause()
        player.close()
        player.leave()
        await soon()

        expect(Fake.all).toEqual([])
        expect(player.phase).toBe('closed')
    })

    it('which is made at the first press, and plays every other video as well', async () => {
        player.play(one, 95)
        expect(player.isOpen('a')).toBe(true) // it is shown before it is told anything
        expect(Fake.all).toEqual([])
        await soon()
        expect(frame().take()).toEqual([['made', 'first', 95]])
        frame().says({ state: 'playing' })

        player.play(two, 12)
        await soon()

        expect(Fake.all).toHaveLength(1)
        expect(frame().take()).toEqual([['stop'], ['play', 'second', 12]])
        expect([player.isOpen('a'), player.isOpen('b')]).toEqual([false, true])
    })

    it('also after a time without an open gist, as on the way through the list of a phone', async () => {
        await playing()
        player.leave()
        expect(frame().take()).toEqual([['stop']])
        await soon()

        player.play(two, 0)
        await soon()

        expect(Fake.all).toHaveLength(1)
        expect(frame().take()).toEqual([['play', 'second', 0]])
    })

    it('until it is removed, and the next press makes another one', async () => {
        await playing()
        player.remove()
        expect(frame().isRemoved).toBe(true)
        expect(player.phase).toBe('closed')

        player.play(one, 5)
        await soon()

        expect(Fake.all).toHaveLength(2)
        expect(frame().take()).toEqual([['made', 'first', 5]])
    })
})

describe('another time of the open video', () => {
    it('moves the same player there', async () => {
        await playing()
        player.play(one, 200)
        await soon()

        expect(frame().take()).toEqual([['goTo', 200]])
        expect(player.time).toBe(200)
    })

    it.each(['at once', 'a moment later'])(
        'pressed %s, before the player has answered: the last one counts',
        async (when) => {
            player.play(one, 10)
            if (when !== 'at once') await soon()
            player.play(one, 20)
            player.play(one, 30)
            await soon()

            expect(Fake.all).toHaveLength(1)
            expect(frame().take()).toEqual(
                when === 'at once'
                    ? [['made', 'first', 30]]
                    : [
                          ['made', 'first', 10],
                          ['goTo', 30],
                      ],
            )
            expect(player.second('a')).toBe(30)
        },
    )
})

describe('when it is closed', () => {
    it('it is stopped, and what it still says counts for nothing', async () => {
        await playing()
        player.close()
        frame().says({ state: 'paused', time: 61 })

        expect(frame().take()).toEqual([['stop']])
        expect([player.phase, player.time, player.isOpen('a')]).toEqual(['closed', null, false])
    })

    it('before it has answered, it is given up: it would begin to play by itself', async () => {
        player.play(one, 10)
        await soon()
        player.close()

        expect(frame().isRemoved).toBe(true)
    })

    it('before it was even made, none is made', async () => {
        player.play(one, 10)
        player.leave()
        await soon()

        expect(Fake.all).toEqual([])
    })

    it('it does not play any more, whoever wants it', async () => {
        await playing()
        player.close()
        frame().take()
        frame().says({ state: 'playing' }) // a key of the keyboard for media, for example

        expect(frame().take()).toEqual([['stop']])
        expect(player.phase).toBe('closed')
    })

    it('by the end of the video, it is stopped too', async () => {
        await playing()
        frame().says({ state: 'ended' })

        expect(frame().take()).toEqual([['stop']])
        expect(player.isOpen('a')).toBe(false)
    })
})

describe('when the video is opened on YouTube', () => {
    it.each<[string, News]>([
        ['plays', { state: 'playing' }],
        ['was paused', { state: 'paused' }], // and has perhaps just been told to go on
    ])('the player that %s is paused', async (_, news) => {
        await playing()
        frame().says(news)
        player.pause()

        expect(frame().take()).toEqual([['pause']])
    })

    it('the player that only begins to play is paused as soon as it does', async () => {
        player.play(one, 10)
        await soon()
        frame().take()
        player.pause()
        expect(frame().take()).toEqual([])

        frame().says({ state: 'loading' })
        expect(frame().take()).toEqual([])
        frame().says({ state: 'playing' })
        expect(frame().take()).toEqual([['pause']])

        frame().says({ state: 'playing' }) // the owner goes on in the player
        expect(frame().take()).toEqual([])
    })

    it('unless a time was pressed after that', async () => {
        player.play(one, 10)
        await soon()
        player.pause()
        player.play(one, 20)
        await soon()
        frame().take()
        frame().says({ state: 'playing' })

        expect(frame().take()).toEqual([])
    })
})

describe('the second where YouTube is opened', () => {
    it('is the one that plays, or else the one that was asked for, or the beginning', async () => {
        expect(player.second('a')).toBe(0)
        player.play(one, 60)
        await soon()
        expect(player.second('a')).toBe(60)
        frame().says({ state: 'playing', time: 60 })
        runs(60, 3.5)
        expect(player.second('a')).toBe(63)
        expect(player.second('b')).toBe(0)

        player.close()
        expect(player.second('a')).toBe(0)
    })
})

it('gets the focus when that is wanted, once it is there', async () => {
    player.play(one, 0, { takesFocus: true })
    await soon()

    expect(frame().take()).toEqual([['made', 'first', 0], ['focus']])
})

describe('a player that says nothing', () => {
    it('has failed 10 seconds after the press, and is given up', async () => {
        player.play(one, 60)
        await vi.advanceTimersByTimeAsync(9_900)
        expect(player.phase).toBe('starting')
        const first = frame()

        await vi.advanceTimersByTimeAsync(200)

        expect([player.phase, player.problem, first.isRemoved]).toEqual(['failed', 'silent', true])
        expect(player.second('a')).toBe(60)
    })

    it('also when it is one that was kept, and other times are pressed meanwhile', async () => {
        await playing()
        player.play(two, 60)
        await vi.advanceTimersByTimeAsync(6_000)
        player.play(two, 70)

        await vi.advanceTimersByTimeAsync(4_100)

        expect(player.problem).toBe('silent')
        expect(player.second('b')).toBe(70)
    })

    it.each<[string, () => unknown]>([
        ['it says anything', () => frame().says({})],
        ['it plays', () => frame().says({ state: 'playing' })],
        ['it is closed', () => player.close()],
    ])('but not when %s in time', async (_, act) => {
        player.play(one, 60)
        await vi.advanceTimersByTimeAsync(9_000)
        act()
        await vi.advanceTimersByTimeAsync(20_000)

        expect(player.problem).toBeNull()
    })

    it('and another gist has 10 seconds of its own', async () => {
        player.play(one, 0)
        await vi.advanceTimersByTimeAsync(9_000)
        player.leave()
        player.play(two, 0)

        await vi.advanceTimersByTimeAsync(9_000)
        expect(player.phase).toBe('starting')
        await vi.advanceTimersByTimeAsync(1_100)
        expect(player.phase).toBe('failed')
    })
})

describe('a press in the player is needed', () => {
    const answered = async () => {
        player.play(one, 60)
        await soon()
        frame().says({ state: 'new' })
    }

    it('when the browser says so, at once, and until it plays', async () => {
        await answered()
        expect(player.needsPress).toBe(false)
        frame().says({ isBlocked: true })
        expect(player.needsPress).toBe(true)

        player.play(one, 80) // that does not help
        await soon()
        expect(player.needsPress).toBe(true)

        frame().says({ state: 'playing' })
        expect(player.needsPress).toBe(false)
        frame().says({ state: 'paused' })
        await vi.advanceTimersByTimeAsync(20_000)
        expect(player.needsPress).toBe(false)
    })

    it('when it neither plays nor loads 4 seconds after its first message', async () => {
        player.play(one, 60)
        await vi.advanceTimersByTimeAsync(5_000)
        frame().says({})
        await vi.advanceTimersByTimeAsync(3_900)
        expect(player.needsPress).toBe(false)

        await vi.advanceTimersByTimeAsync(200)
        expect(player.needsPress).toBe(true)
        expect(player.phase).toBe('starting') // and it is not taken for a failure
        await vi.advanceTimersByTimeAsync(60_000)
        expect(player.phase).toBe('starting')
    })

    it('not while it loads, however long that takes, but when it stops loading and does not play', async () => {
        await answered()
        frame().says({ state: 'loading' })
        await vi.advanceTimersByTimeAsync(8_000)
        expect(player.needsPress).toBe(false)

        frame().says({ state: 'ready' })
        expect(player.needsPress).toBe(true)
    })

    it.each<[string, () => unknown]>([
        ['when it plays', () => frame().says({ state: 'playing' })],
        ['when it is closed', () => player.close()],
    ])('not %s in time', async (_, act) => {
        await answered()
        await vi.advanceTimersByTimeAsync(3_000)
        act()
        await vi.advanceTimersByTimeAsync(20_000)

        expect(player.needsPress).toBe(false)
    })

    it('and another gist begins anew, also with the player that was kept', async () => {
        await answered()
        frame().says({ isBlocked: true })
        player.leave()
        player.play(two, 0)
        await soon()
        expect(player.needsPress).toBe(false)

        frame().says({ state: 'new' })
        await vi.advanceTimersByTimeAsync(4_100)
        expect(player.needsPress).toBe(true)
    })

    it('and that press is not undone, although YouTube was opened before', async () => {
        await answered()
        frame().says({ isBlocked: true })
        player.pause()
        frame().take()
        frame().says({ state: 'playing' })

        expect(frame().take()).toEqual([])
    })
})

describe('after a failure', () => {
    it.each(['Try again', 'another time'])('%s makes a new player', async (what) => {
        await playing()
        frame().says({ problem: 'failed' })
        const before = frame()
        expect([player.phase, player.problem, before.isRemoved]).toEqual(['failed', 'failed', true])
        expect(player.isOpen('a')).toBe(true)

        if (what === 'Try again') player.tryAgain()
        else player.play(one, 200)
        expect([player.phase, player.problem]).toEqual(['starting', null])
        await soon()

        expect(Fake.all).toHaveLength(2)
        expect(frame().take()).toEqual(
            what === 'Try again' ? [['made', 'first', 61], ['focus']] : [['made', 'first', 200]], // goes on where it was
        )
        await vi.advanceTimersByTimeAsync(10_100) // and has its own limits
        expect(player.problem).toBe('silent')
    })

    it('of one that never answered, "Try again" plays from the moment that was asked for', async () => {
        player.play(one, 95)
        await vi.advanceTimersByTimeAsync(10_100)
        frame().take()
        player.tryAgain()
        await soon()

        expect(frame().take()).toEqual([['made', 'first', 95], ['focus']])
        frame().says({ state: 'playing', time: 95 })
        expect(player.phase).toBe('playing')
    })

    it('closing it brings back what was there before', async () => {
        await playing()
        frame().says({ problem: 'failed' })
        player.close()

        expect([player.phase, player.problem, player.isRefused('a')]).toEqual(['closed', null, false])
    })
})

describe('a video that YouTube does not play here', () => {
    const refused = async () => {
        player.play(one, 95)
        await soon()
        frame().says({ problem: 'refused' })
    }

    it('is known until the gist is left, also when the message is closed', async () => {
        expect(player.isRefused('a')).toBe(false)
        await refused()
        expect([player.problem, player.isRefused('a'), player.isRefused('b')]).toEqual(['refused', true, false])
        expect(player.second('a')).toBe(95)

        player.close()
        expect([player.problem, player.isRefused('a')]).toEqual([null, true])

        player.leave()
        expect(player.isRefused('a')).toBe(false)
    })

    it('leaves the player there for the next gist', async () => {
        await refused()
        player.leave()
        frame().take()
        player.play(two, 0)
        await soon()

        expect(Fake.all).toHaveLength(1)
        expect(frame().take()).toEqual([['play', 'second', 0]])
    })
})

describe('a video counts as watched', () => {
    const starts = async (video = one, at = 60) => {
        player.play(video, at)
        await soon()
        frame().says({ state: 'playing', time: at })
    }

    it('when it has played for more than the seconds that are set, once', async () => {
        await starts()
        runs(60, 3)
        expect(marked).toEqual([])

        runs(63, 0.25)
        expect(marked).toEqual(['a'])
        runs(63.25, 20)
        expect(marked).toEqual(['a'])
    })

    it('and pauses and jumps are left out, and what is played before and after them is added up', async () => {
        await starts()
        runs(60, 2)
        frame().says({ state: 'paused', time: 62 })
        vi.advanceTimersByTime(60_000)
        frame().says({ state: 'playing', time: 62 })
        frame().says({ time: 122 }) // moved in the player
        player.play(one, 300)
        await soon()
        frame().says({ state: 'loading', time: 300 })
        frame().says({ state: 'playing', time: 300 })
        runs(300, 1)
        expect(marked).toEqual([])

        runs(301, 0.25)
        expect(marked).toEqual(['a'])
    })

    it('not while an advertisement runs, in which the time of the video stands still', async () => {
        await starts()
        for (let n = 0; n < 60; n++) {
            vi.advanceTimersByTime(250)
            frame().says({ time: 60 })
        }

        expect(marked).toEqual([])
    })

    it('and each opening begins anew, of this video and of another one', async () => {
        await starts()
        runs(60, 2)
        player.close()
        await starts()
        runs(60, 2)
        player.leave()
        await starts(two, 0)
        runs(0, 2)
        expect(marked).toEqual([])

        runs(2, 2)
        player.close()
        await starts(two, 0)
        runs(0, 4)
        expect(marked).toEqual(['b', 'b']) // which does no harm
    })

    it('with 0 seconds as soon as it goes on, and not before', async () => {
        watchedAfter = 0
        await starts()
        expect(marked).toEqual([])

        runs(60, 0.25)
        expect(marked).toEqual(['a'])
    })

    it('as soon as Winnow has said the number, when that comes only while it plays', async () => {
        watchedAfter = null
        await starts()
        runs(60, 10)
        expect(marked).toEqual([])

        watchedAfter = 5
        runs(70, 0.25)
        expect(marked).toEqual(['a'])
    })
})

/** The first one stands alone, the other two touch. */
const parts: Part[] = [
    { start: 100, end: 130 },
    { start: 200, end: 230 },
    { start: 230, end: 260 },
]
/** Goes on for some seconds and says the same time in all of them. */
function stands(at: number, seconds: number) {
    for (let n = 1; n <= seconds * 4; n++) {
        vi.advanceTimersByTime(250)
        frame().says({ time: at })
    }
}
/** Plays the marked points of the first gist, and lets the first one run for a second. */
async function playingParts(all = parts) {
    player.parts = () => all
    player.playMarked(one, { takesFocus: true })
    await soon()
    frame().says({ state: 'playing', time: all[0]!.start })
    runs(all[0]!.start, 1)
}
/** The player says once more where it is, after a moment. */
function says(time: number) {
    vi.advanceTimersByTime(250)
    frame().says({ time })
}
/** The player gets to where it was just sent, after so many seconds. */
function arrives(at: number, after = 0.1) {
    vi.advanceTimersByTime(after * 1000)
    frame().says({ state: 'loading', time: at })
    frame().says({ state: 'playing', time: at })
}

describe('only the marked points', () => {
    it('begin with the first one, like any video, and are known at the player', async () => {
        player.parts = () => parts
        player.playMarked(one, { takesFocus: true })
        expect([player.isOpen('a'), player.part, player.partNumber]).toEqual([true, parts[0], 0])
        await soon()

        expect(frame().take()).toEqual([['made', 'first', 100], ['focus']])
        frame().says({ state: 'playing', time: 100 })
        runs(100, 1)
        expect([player.phase, player.time, player.partNumber]).toEqual(['playing', 101, 0])
    })

    it('are not what "Play video" and a time play', async () => {
        player.parts = () => parts
        await playing(one, 100)

        expect([player.part, player.partNumber]).toEqual([null, -1])
        runs(101, 40)
        expect(frame().take()).toEqual([])
    })

    it('go on with the next one when one is over, with one command, and without what comes before a start', async () => {
        await playingParts()
        frame().take()
        const beforeStart = vi.fn(() => Promise.resolve())
        player.beforeStart = beforeStart // it would bring the player into sight, and Winnow must not scroll by itself
        runs(101, 28.75)
        expect([frame().take(), player.partNumber]).toEqual([[], 0])

        runs(129.75, 0.25)

        expect(frame().take()).toEqual([['goTo', 200]])
        expect([player.partNumber, player.time]).toEqual([1, 200])
        frame().says({ time: 130.1 }) // once more the old time
        arrives(200)
        runs(200, 2)
        expect([frame().take(), player.time, beforeStart.mock.calls]).toEqual([[], 202, []])
    })

    it('go on without a command where the next one begins at the end of the last', async () => {
        await playingParts(parts.slice(1))
        frame().take()

        runs(201, 32)

        expect([frame().take(), player.partNumber, player.time]).toEqual([[], 1, 233])
    })

    it('close the player after the last one, as at the end of a video', async () => {
        await playingParts(parts.slice(0, 1))
        frame().take()

        runs(101, 29)

        expect(frame().take()).toEqual([['stop']])
        expect([player.phase, player.part, player.isOpen('a')]).toEqual(['closed', null, false])
    })

    it('end with the video when nothing comes after the last one', async () => {
        await playingParts([{ start: 100, end: null }])
        frame().take()
        runs(101, 400)
        expect([frame().take(), player.partNumber]).toEqual([[], 0])

        frame().says({ state: 'ended' })

        expect([player.phase, player.part]).toEqual(['closed', null])
    })

    it('are over as soon as Winnow learns it, however late that is', async () => {
        await playingParts()
        frame().take()
        vi.advanceTimersByTime(35_000)

        frame().says({ time: 136 })

        expect([frame().take(), player.partNumber]).toEqual([[['goTo', 200]], 1])
    })

    it('are not over while an advertisement runs or the video loads', async () => {
        await playingParts()
        runs(101, 28)
        frame().take()

        frame().says({ state: 'loading', time: 129 })
        stands(129, 60)

        expect([frame().take(), player.partNumber]).toEqual([[], 0])
    })

    it('do not move a video that is paused at the end of one, until it goes on', async () => {
        await playingParts()
        runs(101, 28.75)
        frame().take()
        frame().says({ state: 'paused', time: 130 })
        expect(frame().take()).toEqual([])

        frame().says({ state: 'playing', time: 130 })

        expect(frame().take()).toEqual([['goTo', 200]])
    })

    describe('when a player takes long', () => {
        it.each([
            ['stands still', stands],
            ['plays on', runs],
        ])('for a jump, and still says where it was and %s: none is skipped', async (_, goesOn) => {
            await playingParts()
            runs(101, 29)
            frame().take()

            goesOn(130, 8)
            expect([frame().take(), player.partNumber]).toEqual([[], 1])
            expect(player.time).toBe(200) // or else the entry after the last part would be the current one

            arrives(200)
            runs(200, 29.75)
            expect([frame().take(), player.partNumber]).toEqual([[], 2]) // these two touch
        })

        it('for a jump back, none is skipped either', async () => {
            await playingParts()
            runs(101, 29)
            arrives(200)
            runs(200, 35)
            player.playMarked(one)
            await soon()
            frame().take()

            stands(150, 8)
            expect([frame().take(), player.partNumber, player.time]).toEqual([[], 0, 100])

            arrives(100)
            runs(100, 30)
            expect(frame().take()).toEqual([['goTo', 200]])
        })
    })

    describe('when nothing was said until one was over', () => {
        const short: Part[] = [parts[0]!, { start: 200, end: 203 }, { start: 300, end: 330 }]

        it('the next one plays all the same', async () => {
            await playingParts(short)
            runs(101, 29)
            frame().take()
            vi.advanceTimersByTime(5_000)

            frame().says({ time: 205 })

            expect([frame().take(), player.partNumber]).toEqual([[['goTo', 300]], 2])
        })

        it('also for the first one', async () => {
            player.parts = () => short.slice(1)
            player.playMarked(one)
            await soon()
            frame().says({ state: 'playing', time: 200 })
            frame().take()
            vi.advanceTimersByTime(5_000)

            frame().says({ time: 205 })

            expect(frame().take()).toEqual([['goTo', 300]])
        })

        it('also after a press in the middle of one', async () => {
            await playingParts()
            player.play(one, 210)
            await soon()
            frame().take()
            vi.advanceTimersByTime(55_000)

            frame().says({ time: 265 })

            expect([frame().take(), player.phase]).toEqual([[['stop']], 'closed']) // 200 and 230 touch, and are the last ones
        })
    })

    it('count as watched like the whole video', async () => {
        await playingParts()
        expect(marked).toEqual([])
        runs(101, 2.25)
        expect(marked).toEqual(['a'])
    })
})

describe('choosing between the whole video and the marked points', () => {
    /** Three parts, of which the last two touch, and something after them. */
    const isWhole = () => expect([player.part, player.partNumber]).toEqual([null, -1])
    const isPart = (n: number) => expect(player.partNumber).toBe(n)

    it('to the whole video goes on without a command, and past the end of the part', async () => {
        await playingParts()
        frame().take()

        player.toWhole()
        isWhole()
        runs(101, 60)

        isWhole()
        expect([frame().take(), player.phase, player.time]).toEqual([[], 'playing', 161])
    })

    it('leaves the whole video whole, also in a marked part and with other ones', async () => {
        player.parts = () => parts
        await playing(one, 95)
        frame().take()
        runs(96, 40)
        player.parts = () => [{ start: 130, end: 140 }]
        player.partsChanged()
        runs(136, 40)

        isWhole()
        expect(frame().take()).toEqual([])
    })

    it('to the marked points within one goes on without a command, and to the next when it is over', async () => {
        player.parts = () => parts
        await playing(one, 95)
        runs(96, 14)
        frame().take()

        player.toMarked()
        isPart(0)
        expect(frame().take()).toEqual([])

        runs(110, 20)
        expect(frame().take()).toEqual([['goTo', 200]])
        isPart(1)
    })

    it.each([
        ['before all of them', 20, 0],
        ['between two', 150, 1],
        ['at the very end of one', 130, 1],
        ['after the last one', 400, 0],
    ])('to the marked points %s begins the next one, or else the first', async (_, from, n) => {
        player.parts = () => parts
        await playing(one, from - 1)
        frame().take()

        player.toMarked()
        await soon()

        isPart(n)
        expect(frame().take()).toEqual([['goTo', parts[n]!.start]])
        expect(player.time).toBe(parts[n]!.start)
    })

    it('a paused video stays paused, unless it has to go to another part', async () => {
        await playingParts()
        frame().says({ state: 'paused', time: 101 })
        frame().take()

        player.toWhole()
        player.toMarked()
        isPart(0)
        expect([frame().take(), player.phase]).toEqual([[], 'paused'])

        player.toWhole()
        frame().says({ time: 150 }) // moved with its own controls
        player.toMarked()
        await soon()
        expect(frame().take()).toEqual([['goTo', 200]])
    })

    it('works before the player has said a word', async () => {
        player.parts = () => parts
        player.playMarked(one)
        await soon()
        frame().take()

        player.toWhole()
        isWhole()
        player.toMarked()
        isPart(0)
        expect(frame().take()).toEqual([])

        frame().says({ state: 'playing', time: 100 })
        runs(100, 30)
        expect(frame().take()).toEqual([['goTo', 200]])
    })

    it('while the player is on its way counts where it was sent', async () => {
        player.parts = () => parts
        await playing(one, 10)
        player.play(one, 210)
        await soon()
        frame().take()

        player.toMarked()
        isPart(1)
        stands(11, 5) // it is slow
        isPart(1)
        expect(frame().take()).toEqual([])
        arrives(210)
        isPart(1)
    })

    it('does nothing when that is what plays, or when no video is open', async () => {
        player.parts = () => parts
        player.toMarked()
        player.next()
        player.previous()
        expect([player.phase, player.part]).toEqual(['closed', null])
        expect(Fake.all).toEqual([])

        await playingParts()
        frame().take()
        player.toMarked()
        await soon()
        isPart(0)
        expect(frame().take()).toEqual([])
    })
})

describe('a press while only the marked points play', () => {
    it.each([
        ['at the start of another one', 200, 1],
        ['within another one', 215, 1],
        ['within the same one', 120, 0],
    ])('%s plays that one, and then those after it', async (_, at, n) => {
        await playingParts()
        frame().take()

        player.play(one, at)
        await soon()

        expect(player.partNumber).toBe(n)
        expect(frame().take()).toEqual([['goTo', at]])
        arrives(at)
        runs(at, parts[n]!.end! - at)
        expect(player.partNumber).toBe(n + 1)
    })

    it('outside of them plays the whole video from there', async () => {
        await playingParts()
        player.play(one, 150)
        await soon()
        frame().take()
        expect(player.part).toBeNull()

        arrives(150)
        runs(150, 60)
        expect([player.part, frame().take()]).toEqual([null, []])
    })

    it('"Next" begins the next one at once, and does nothing in the last', async () => {
        await playingParts()
        frame().take()

        player.next()
        await soon()
        expect([player.partNumber, player.time, frame().take()]).toEqual([1, 200, [['goTo', 200]]])

        arrives(200)
        player.next()
        player.next()
        player.next()
        await soon()
        expect([player.partNumber, frame().take()]).toEqual([2, [['goTo', 230]]])
        arrives(230)
        runs(230, 30)
        expect(player.phase).toBe('closed')
    })

    it('"Next" three times quickly goes three on, and tells the player only the last', async () => {
        await playingParts([...parts, { start: 300, end: 330 }])
        frame().take()

        player.next()
        player.next()
        player.next()
        await soon()

        expect([player.partNumber, frame().take()]).toEqual([3, [['goTo', 300]]])
    })

    it('"Previous" begins the same one again, or within its first three seconds the one before', async () => {
        await playingParts()
        player.play(one, 200)
        await soon()
        arrives(200)
        runs(200, 4)
        frame().take()

        player.previous()
        await soon()
        expect([player.partNumber, frame().take()]).toEqual([1, [['goTo', 200]]])

        arrives(200)
        runs(200, 2)
        player.previous()
        await soon()
        expect([player.partNumber, frame().take()]).toEqual([0, [['goTo', 100]]])

        player.previous() // right away
        await soon()
        expect([player.partNumber, frame().take()]).toEqual([0, [['goTo', 100]]])
    })

    it('"Previous" right after the press of a time far into one begins that one again', async () => {
        await playingParts([
            { start: 100, end: 160 },
            { start: 200, end: 260 },
        ])
        player.play(one, 240)
        await soon()
        frame().take()

        player.previous()
        await soon()

        expect([player.partNumber, frame().take()]).toEqual([1, [['goTo', 200]]])
    })

    it('"Next" and "Previous" play a paused video', async () => {
        await playingParts()
        frame().says({ state: 'paused', time: 101 })
        frame().take()
        player.next()
        await soon()
        expect(frame().take()).toEqual([['goTo', 200]]) // which also plays
    })
})

describe('the video that the owner moves with the controls of the player, while only the marked points play', () => {
    it.each([
        ['ahead', 150],
        ['back', 50],
        ['far after the last one', 500],
    ])('%s to a place outside plays the whole video from there', async (_, to) => {
        await playingParts()
        frame().take()

        says(to)
        expect(player.part).toBeNull()

        runs(to, 100)
        expect([player.part, frame().take()]).toEqual([null, []])
    })

    it('to another marked part plays that one, and then those after it', async () => {
        await playingParts()
        frame().take()
        says(225)
        expect(player.partNumber).toBe(1)
        runs(225, 36)
        expect(player.phase).toBe('closed')
    })

    it('also while it is paused', async () => {
        await playingParts()
        frame().says({ state: 'paused', time: 101 })
        vi.advanceTimersByTime(60_000)
        frame().says({ time: 150 })
        expect(player.part).toBeNull()
    })
})

describe('what does not change what plays', () => {
    it('a pause, and "Watch on YouTube"', async () => {
        await playingParts()
        player.pause()
        frame().says({ state: 'paused', time: 101 })
        vi.advanceTimersByTime(600_000)
        frame().says({ state: 'playing', time: 101 })
        expect(player.partNumber).toBe(0)
    })

    it('"Try again" goes on where it was, also in a part whose beginning is not a whole second', async () => {
        await playingParts([parts[0]!, { start: 200.7, end: 230 }])
        player.next()
        await soon()
        frame().says({ problem: 'failed' })
        expect([player.phase, player.partNumber]).toEqual(['failed', 1])

        player.tryAgain()
        await soon()

        expect(player.partNumber).toBe(1)
        expect(frame().take()[0]).toEqual(['made', 'first', 200])
        frame().says({ state: 'playing', time: 200 })
        runs(200, 30)
        expect(player.phase).toBe('closed')
    })

    it('another video, or the same one after it was closed, does: it begins whole', async () => {
        await playingParts()
        player.play(two, 0)
        expect(player.part).toBeNull()

        player.playMarked(one)
        player.close()
        expect(player.part).toBeNull()
        player.play(one, 0)
        expect(player.part).toBeNull()
    })
})

describe('other marked parts while they play', () => {
    const change = (all: Part[]) => {
        player.parts = () => all
        player.partsChanged()
    }

    it.each([
        ['the same ones', parts, 0],
        [
            'one that lies around this moment',
            [
                { start: 50, end: 90 },
                { start: 95, end: 180 },
            ],
            1,
        ],
    ])('%s: it goes on, by the new ones, without a command', async (_, all, n) => {
        await playingParts()
        frame().take()

        change(all.map((part) => ({ ...part })))

        expect([player.partNumber, frame().take()]).toEqual([n, []])
        runs(101, all[n]!.end! - 101)
        expect(all[n + 1] ? player.partNumber : player.phase).toBe(all[n + 1] ? n + 1 : 'closed')
    })

    it.each([
        ['none', []],
        ['none at this moment', [{ start: 300, end: 330 }]],
    ])('%s: the whole video goes on', async (_, all) => {
        await playingParts()
        frame().take()
        change(all)
        runs(101, 100)
        expect([player.part, player.phase, frame().take()]).toEqual([null, 'playing', []])
    })

    it('while the player is on its way count where it was sent', async () => {
        await playingParts()
        runs(101, 29)
        frame().take()
        change([{ start: 190, end: 220 }])
        expect(player.partNumber).toBe(0)
        stands(130, 5)
        expect([player.partNumber, player.time, frame().take()]).toEqual([0, 200, []])
        arrives(200)
        expect(player.partNumber).toBe(0)
    })
})
