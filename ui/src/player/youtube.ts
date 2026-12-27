/*
 * The one file that knows YouTube's player: its address, and the messages to and from it (specs/006-video-player/contracts/player.md).
 * YouTube does not document the messages. Its script would speak the same ones, but with all rights of this page (research R1).
 */

/** Of YouTube's servers with a player, this one stores less about the viewer (FR-032). */
const server = 'https://www.youtube-nocookie.com'
const greetEvery = 250

const states = {
    '-1': 'new',
    '0': 'ended',
    '1': 'playing',
    '2': 'paused',
    '3': 'loading',
    '5': 'ready',
} as const
export type State = (typeof states)[keyof typeof states]

/** YouTube does not play the video on other pages. It says the same of one that is not there. */
const refusals = [100, 101, 150]

/** What a message says. Without anything in it, it still says that the player is there. */
export type News = {
    state?: State
    time?: number
    speed?: number
    problem?: 'refused' | 'failed'
    /** The browser wants a press in the player. */
    isBlocked?: true
}

type Info = {
    playerState?: number
    currentTime?: number
    playbackRate?: number
    videoData?: { video_id?: string }
}

export type Page = Pick<EventTarget, 'addEventListener' | 'removeEventListener'> & {
    readonly origin: string
    makeFrame: () => HTMLIFrameElement
}
const thisPage: () => Page = () => ({
    addEventListener: window.addEventListener.bind(window),
    removeEventListener: window.removeEventListener.bind(window),
    origin: location.origin,
    makeFrame: () => document.createElement('iframe'),
})

/** YouTube's player in a frame. It starts to load, and to play, as soon as it is made. */
export class YouTube {
    readonly #frame: HTMLIFrameElement
    readonly #greeting: ReturnType<typeof setInterval>
    #hasAnswered = false
    /** Messages can still be about the video before, and most do not say so. They count from the first one on that names this video. */
    #isNamed = false
    #soon: number | null = null

    constructor(
        host: Pick<Element, 'append'>,
        private video: string,
        seconds: number,
        private readonly tell: (news: News) => void,
        private readonly page = thisPage(),
    ) {
        const settings = { enablejsapi: 1, autoplay: 1, playsinline: 1, rel: 0, start: seconds, origin: page.origin }
        const query = new URLSearchParams(Object.entries(settings).map(([name, value]) => [name, String(value)]))
        const frame = page.makeFrame()
        frame.title = 'Video player'
        frame.allow = 'autoplay; encrypted-media; fullscreen; picture-in-picture'
        // YouTube refuses to play where it is not told whose page it is on. A proxy may have a stricter rule for the page.
        frame.referrerPolicy = 'strict-origin-when-cross-origin'
        frame.src = `${server}/embed/${encodeURIComponent(video)}?${query}`
        this.#frame = frame
        page.addEventListener('message', this.#hear)
        // It listens some time before it has loaded, and nothing tells when.
        this.#greeting = setInterval(() => this.#say({ event: 'listening' }), greetEvery)
        host.append(frame)
    }

    get hasAnswered(): boolean {
        return this.#hasAnswered
    }

    /** Another video in the same player, or the same one again after it was stopped. */
    play(video: string, seconds: number): void {
        this.video = video
        this.#isNamed = false
        this.#command('loadVideoById', { videoId: video, startSeconds: seconds })
    }

    goTo(seconds: number): void {
        if (!this.#hasAnswered) {
            this.#soon = seconds
            return
        }
        this.#command('seekTo', seconds, true)
        this.#command('playVideo')
    }

    pause(): void {
        this.#command('pauseVideo')
    }

    stop(): void {
        this.#command('stopVideo')
    }

    focus(): void {
        this.#frame.focus({ preventScroll: true })
    }

    remove(): void {
        clearInterval(this.#greeting)
        this.page.removeEventListener('message', this.#hear)
        this.#frame.remove()
    }

    #command(func: string, ...args: unknown[]): void {
        this.#say({ event: 'command', func, args })
    }

    #say(message: object): void {
        this.#frame.contentWindow?.postMessage(JSON.stringify({ ...message, id: 1, channel: 'widget' }), server)
    }

    readonly #hear = (event: Event): void => {
        const { source, origin, data } = event as MessageEvent<unknown>
        if (source !== this.#frame.contentWindow || origin !== server || typeof data !== 'string') return
        const message = read(data)
        if (message === null) return
        if (!this.#hasAnswered) this.#answered()
        this.tell(this.#newsOf(message))
    }

    #answered(): void {
        this.#hasAnswered = true
        clearInterval(this.#greeting)
        for (const name of ['onStateChange', 'onError', 'onAutoplayBlocked']) this.#command('addEventListener', name)
        if (this.#soon !== null) this.goTo(this.#soon)
    }

    #newsOf({ event, info }: { event?: unknown; info?: unknown }): News {
        if (event === 'onAutoplayBlocked') return { isBlocked: true }
        if (event === 'initialDelivery' || event === 'infoDelivery') {
            const { playerState, currentTime, playbackRate, videoData } = (info ?? {}) as Info
            if (videoData?.video_id !== undefined) this.#isNamed = videoData.video_id === this.video
            if (!this.#isNamed) return {}
            return {
                ...stateOf(playerState),
                ...(currentTime !== undefined && { time: currentTime }),
                ...(playbackRate !== undefined && { speed: playbackRate }),
            }
        }
        if (!this.#isNamed) return {}
        if (event === 'onStateChange') return stateOf(info)
        if (event === 'onError') return { problem: refusals.includes(info as number) ? 'refused' : 'failed' }
        return {}
    }
}

function read(text: string): { event?: unknown; info?: unknown } | null {
    try {
        const message: unknown = JSON.parse(text)
        return typeof message === 'object' ? message : null
    } catch {
        return null
    }
}

function stateOf(number: unknown): Pick<News, 'state'> {
    const state = (states as Record<string, State | undefined>)[String(number)]
    return state === undefined ? {} : { state }
}
