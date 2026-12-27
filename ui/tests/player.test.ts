import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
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
    player = new Player((...from) => new Fake(...from))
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
