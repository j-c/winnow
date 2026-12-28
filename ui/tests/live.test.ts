import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { Live, type Handlers } from '../src/api/live'

/** Stands in for the browser's EventSource. */
class Source extends EventTarget {
    static all: Source[] = []
    static get last() {
        return Source.all.at(-1)!
    }
    readyState = 0
    onerror: (() => void) | null = null
    constructor(readonly url: string) {
        super()
        Source.all.push(this)
    }
    close() {
        this.readyState = 2
    }
    say(name: string, data: unknown) {
        this.dispatchEvent(new MessageEvent(name, { data: JSON.stringify(data) }))
    }
    ready(interfaceVersion = 'a', watchedAfterSeconds = 3) {
        this.readyState = 1
        this.say('ready', { heartbeatSeconds: 10, interfaceVersion, watchedAfterSeconds })
    }
    fail(readyState: 0 | 2) {
        this.readyState = readyState
        this.onerror?.()
    }
}

class Page extends EventTarget {
    visibilityState: 'visible' | 'hidden' = 'visible'
    turn(state: 'visible' | 'hidden') {
        this.visibilityState = state
        this.dispatchEvent(new Event('visibilitychange'))
    }
}

let page: Page
let others: EventTarget
let live: Live
let signedIn: boolean
const handlers = { ready: vi.fn(), item: vi.fn(), deleted: vi.fn(), check: vi.fn() } satisfies Handlers

beforeEach(() => {
    vi.useFakeTimers()
    vi.clearAllMocks()
    Source.all = []
    page = new Page()
    others = new EventTarget()
    signedIn = true
    live = new Live(handlers, {
        open: (url) => new Source(url) as unknown as EventSource,
        page: page as unknown as Document,
        window: others,
        hasSession: () => Promise.resolve(signedIn),
    })
    live.start()
})
afterEach(() => {
    live.stop()
    vi.useRealTimers()
})

describe('the stream', () => {
    it('is one, and says when it is there', () => {
        expect(Source.all.map((s) => s.url)).toEqual(['/api/v1/events'])
        expect(live.state.value).toBe('lost')

        Source.last.ready()

        expect(live.state.value).toBe('connected')
        expect(handlers.ready).toHaveBeenCalledWith({
            heartbeatSeconds: 10,
            interfaceVersion: 'a',
            watchedAfterSeconds: 3,
        })
    })

    it('passes every change on', () => {
        Source.last.ready()
        Source.last.say('item', { id: 'a' })
        Source.last.say('deleted', { id: 'b' })
        Source.last.say('check', { running: null })

        expect(handlers.item).toHaveBeenCalledWith({ id: 'a' })
        expect(handlers.deleted).toHaveBeenCalledWith('b')
        expect(handlers.check).toHaveBeenCalledWith(null)
    })
})

describe('a lost connection', () => {
    it.each([
        ['that the browser would try again', 0],
        ['that the browser gave up', 2],
    ] as const)('%s is opened again, and then everything is read again', async (_, readyState) => {
        Source.last.ready()

        Source.last.fail(readyState)
        expect(live.state.value).toBe('lost')
        await vi.advanceTimersByTimeAsync(1000)
        expect(Source.all).toHaveLength(2)
        expect(Source.all[0]!.readyState).toBe(2)
        Source.last.ready()

        expect(live.state.value).toBe('connected')
        expect(handlers.ready).toHaveBeenCalledTimes(2)
    })

    it('is tried again and again until the server is back', async () => {
        for (let attempt = 0; attempt < 5; attempt++) {
            Source.last.fail(2)
            await vi.advanceTimersByTimeAsync(1000)
        }

        expect(Source.all).toHaveLength(6)
        Source.last.ready()
        expect(live.state.value).toBe('connected')
    })

    it('is noticed by silence, although it looks open', async () => {
        Source.last.ready()
        await vi.advanceTimersByTimeAsync(24_900)
        expect(Source.all).toHaveLength(1)
        Source.last.say('alive', {})
        await vi.advanceTimersByTimeAsync(24_900)
        expect(Source.all).toHaveLength(1)

        await vi.advanceTimersByTimeAsync(200)

        expect(Source.all).toHaveLength(2)
        expect(live.state.value).toBe('lost')
    })

    it('is also noticed when the stream never said that it is ready', async () => {
        await vi.advanceTimersByTimeAsync(60_000)

        expect(Source.all.length).toBeGreaterThan(1)
    })

    it('that was closed by us does nothing more', async () => {
        const old = Source.last
        old.ready()
        old.fail(2)
        await vi.advanceTimersByTimeAsync(1000)
        Source.last.ready()

        old.say('item', { id: 'late' })
        old.fail(2)

        expect(handlers.item).not.toHaveBeenCalled()
        expect(live.state.value).toBe('connected')
        await vi.advanceTimersByTimeAsync(2000)
        expect(Source.all).toHaveLength(2)
    })
})

describe('a page in the background', () => {
    it('has no stream, and reads again when it is shown', async () => {
        Source.last.ready()

        page.turn('hidden')
        expect(Source.last.readyState).toBe(2)
        await vi.advanceTimersByTimeAsync(120_000)
        expect(Source.all).toHaveLength(1)

        page.turn('visible')
        expect(Source.all).toHaveLength(2)
        Source.last.ready()
        expect(handlers.ready).toHaveBeenCalledTimes(2)
    })

    it('opens none when a retry was waiting', async () => {
        Source.last.fail(2)
        page.turn('hidden')
        await vi.advanceTimersByTimeAsync(5000)

        expect(Source.all).toHaveLength(1)
    })
})

describe('the owner is told that the connection is missing', () => {
    it('after five seconds, however often it was tried meanwhile, until it is back', async () => {
        Source.last.ready()
        Source.last.fail(2)
        for (let second = 1; second < 5; second++) {
            await vi.advanceTimersByTimeAsync(1000)
            Source.last.fail(2)
        }
        expect(live.isMissed.value).toBe(false)

        await vi.advanceTimersByTimeAsync(2000)
        expect(live.isMissed.value).toBe(true)

        Source.last.ready()
        expect(live.isMissed.value).toBe(false)
        await vi.advanceTimersByTimeAsync(10_000)
        expect(live.isMissed.value).toBe(false)
    })

    it('but not for the time in the background', async () => {
        Source.last.ready()
        page.turn('hidden')
        await vi.advanceTimersByTimeAsync(60_000)
        page.turn('visible')
        await vi.advanceTimersByTimeAsync(4000)

        expect(live.isMissed.value).toBe(false)
    })
})

describe('a new version of the interface', () => {
    it('is one that differs from the first', async () => {
        Source.last.ready('a')
        Source.last.fail(2)
        await vi.advanceTimersByTimeAsync(1000)
        Source.last.ready('a')
        expect(live.isOutdated.value).toBe(false)

        Source.last.fail(2)
        await vi.advanceTimersByTimeAsync(1000)
        Source.last.ready('b')
        expect(live.isOutdated.value).toBe(true)
    })
})

describe('after how many seconds a video counts as watched', () => {
    it('is known as soon as Winnow has said it, stays known, and can change with an update', async () => {
        expect(live.watchedAfterSeconds.value).toBeNull()
        Source.last.ready('a', 20)
        expect(live.watchedAfterSeconds.value).toBe(20)

        Source.last.fail(2)
        expect(live.watchedAfterSeconds.value).toBe(20)
        await vi.advanceTimersByTimeAsync(1000)
        Source.last.ready('b', 0)
        expect(live.watchedAfterSeconds.value).toBe(0)
    })
})

describe('a session that has ended', () => {
    it('is told apart from a lost connection, and is not tried again and again', async () => {
        Source.last.ready()
        signedIn = false
        Source.last.fail(2)
        await vi.advanceTimersByTimeAsync(10_000)

        expect(live.state.value).toBe('signedOut')
        expect(Source.all).toHaveLength(1)
    })

    it.each([
        ['another tab', () => (page.turn('hidden'), page.turn('visible'))],
        ['another window', () => others.dispatchEvent(new Event('focus'))],
    ])('goes on when the owner comes back from signing in in %s', async (_, comeBack) => {
        signedIn = false
        Source.last.fail(2)
        await vi.advanceTimersByTimeAsync(1000)

        signedIn = true
        comeBack()
        expect(live.state.value).toBe('signedOut') // until it is known
        Source.last.ready()

        expect(live.state.value).toBe('connected')
    })
})
