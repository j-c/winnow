import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { type News, YouTube } from '../src/player/youtube'

const server = 'https://www.youtube-nocookie.com'

/** Stands in for the page and for the frame that is made in it. */
class Page extends EventTarget {
    readonly said: { message: Record<string, unknown>; to: string }[] = []
    readonly itsWindow = {
        postMessage: (text: string, to: string) => this.said.push({ message: JSON.parse(text), to }),
    }
    readonly frame = {
        contentWindow: this.itsWindow,
        remove: vi.fn(),
        src: '',
        title: '',
        allow: '',
        referrerPolicy: '',
    }
    readonly origin = 'https://winnow.example.com'
    makeFrame = () => this.frame as unknown as HTMLIFrameElement

    /** What a window says to the page. */
    hear(data: unknown, from: { source?: unknown; origin?: string } = {}) {
        const event = new Event('message')
        this.dispatchEvent(Object.assign(event, { data, source: this.itsWindow, origin: server, ...from }))
    }
    tell(event: string, info?: unknown) {
        this.hear(JSON.stringify({ event, info }))
    }
    /** Every message to the player since the last look, without what all of them have. */
    take() {
        return this.said.splice(0).map(({ message: { id, channel, ...message }, to }) => {
            expect([id, channel, to]).toEqual([1, 'widget', server])
            return message
        })
    }
}

const host = { append: vi.fn() }
let page: Page
let player: YouTube
let news: News[]

const named = (more: object = {}, video = 'first') => ({ videoData: { video_id: video }, ...more })
const command = (func: string, ...args: unknown[]) => ({ event: 'command', func, args })

beforeEach(() => {
    vi.useFakeTimers()
    vi.clearAllMocks()
    page = new Page()
    news = []
    player = new YouTube(host, 'first', 95, (n) => news.push(n), page)
})
afterEach(() => vi.useRealTimers())

describe('the frame', () => {
    it('is that of YouTube which stores less, plays from the moment, and knows whose page it is on', () => {
        const address = new URL(page.frame.src)

        expect(address.origin + address.pathname).toBe(`${server}/embed/first`)
        expect(Object.fromEntries(address.searchParams)).toEqual({
            enablejsapi: '1',
            autoplay: '1',
            playsinline: '1',
            rel: '0',
            start: '95',
            origin: 'https://winnow.example.com',
        })
        expect(page.frame).toMatchObject({
            title: 'Video player',
            allow: 'autoplay; encrypted-media; fullscreen; picture-in-picture',
            referrerPolicy: 'strict-origin-when-cross-origin',
        })
        expect(host.append).toHaveBeenCalledExactlyOnceWith(page.frame)
    })
})

describe('the first words', () => {
    it('are said again until there is an answer, and then what is to be told is asked for', () => {
        vi.advanceTimersByTime(750)
        expect(page.take()).toEqual([{ event: 'listening' }, { event: 'listening' }, { event: 'listening' }])
        expect(player.hasAnswered).toBe(false)

        page.tell('initialDelivery', named({ playerState: -1 }))
        vi.advanceTimersByTime(2000)

        expect(player.hasAnswered).toBe(true)
        expect(page.take()).toEqual(
            ['onStateChange', 'onError', 'onAutoplayBlocked'].map((name) => command('addEventListener', name)),
        )
    })

    it('come before another moment that was asked for meanwhile', () => {
        player.goTo(30)
        player.goTo(200)
        expect(page.take()).toEqual([])

        page.tell('onReady')

        expect(page.take().slice(3)).toEqual([command('seekTo', 200, true), command('playVideo')])
    })
})

describe('what is said to a player that has answered', () => {
    beforeEach(() => {
        page.tell('initialDelivery', named())
        page.take()
    })

    it.each([
        ['another moment', () => player.goTo(70), [command('seekTo', 70, true), command('playVideo')]],
        [
            'another video',
            () => player.play('second', 12),
            [command('loadVideoById', { videoId: 'second', startSeconds: 12 })],
        ],
        ['a pause', () => player.pause(), [command('pauseVideo')]],
        ['the end', () => player.stop(), [command('stopVideo')]],
    ])('%s', (_, say, expected) => {
        say()
        expect(page.take()).toEqual(expected)
    })
})

describe('what the player says', () => {
    beforeEach(() => {
        page.tell('initialDelivery', named())
        news.length = 0
    })

    it.each([
        ['onStateChange', -1, { state: 'new' }],
        ['onStateChange', 0, { state: 'ended' }],
        ['onStateChange', 1, { state: 'playing' }],
        ['onStateChange', 2, { state: 'paused' }],
        ['onStateChange', 3, { state: 'loading' }],
        ['onStateChange', 5, { state: 'ready' }],
        ['onStateChange', 99, {}],
        ['onError', 100, { problem: 'refused' }],
        ['onError', 101, { problem: 'refused' }],
        ['onError', 150, { problem: 'refused' }],
        ['onError', 2, { problem: 'failed' }],
        ['onError', 5, { problem: 'failed' }],
        ['onError', 153, { problem: 'failed' }],
        ['onAutoplayBlocked', undefined, { isBlocked: true }],
        ['infoDelivery', { currentTime: 31.61, playbackRate: 1.5 }, { time: 31.61, speed: 1.5 }],
        [
            'infoDelivery',
            { playerState: 1, currentTime: 33.25, videoData: { video_id: 'first' } },
            { state: 'playing', time: 33.25 },
        ],
        ['infoDelivery', { volume: 80 }, {}],
        ['onReady', null, {}],
        ['apiInfoDelivery', {}, {}],
    ])('%s %j', (event, info, expected) => {
        page.tell(event, info)
        expect(news).toEqual([expected])
    })

    it('about the video before counts for nothing, until it names the one that was asked for', () => {
        player.play('second', 12)

        page.tell('infoDelivery', { currentTime: 34.35 })
        page.tell('onStateChange', 0)
        page.tell('onError', 150)
        page.tell('infoDelivery', named({ playerState: 1, currentTime: 34.6 }))
        page.tell('infoDelivery', { currentTime: 34.8 })
        expect(news).toEqual([{}, {}, {}, {}, {}]) // it is there, and that is all

        page.tell('infoDelivery', named({ playerState: 3, currentTime: 12 }, 'second'))
        page.tell('infoDelivery', { currentTime: 12.3 })
        expect(news.slice(5)).toEqual([{ state: 'loading', time: 12 }, { time: 12.3 }])
    })
})

describe('nothing is taken from', () => {
    const playing = JSON.stringify({ event: 'infoDelivery', info: named({ playerState: 1, currentTime: 5 }) })
    it.each([
        ['another window', playing, { source: {} }],
        ['another server', playing, { origin: 'https://www.youtube.com' }],
        ['words that are no JSON', '{"event":', {}],
        ['JSON that is no message', 'null', {}],
        ['something that is no text', { event: 'onStateChange', info: 1 }, {}],
    ])('%s', (_, data, from) => {
        page.hear(data, from)
        expect(news).toEqual([])
        expect(player.hasAnswered).toBe(false)
    })

    it('a player that was removed', () => {
        player.remove()
        page.hear(playing)
        vi.advanceTimersByTime(1000)

        expect(page.frame.remove).toHaveBeenCalledOnce()
        expect(news).toEqual([])
        expect(page.said).toEqual([])
    })
})
