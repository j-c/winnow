import { nextTick, shallowRef } from 'vue'
import { closed, jumped, opened, type Phase, type Playback, told } from './playback'
import { type News, YouTube } from './youtube'

export type Video = { itemId: string; videoId: string }
export type Frame = Pick<YouTube, 'hasAnswered' | 'play' | 'goTo' | 'pause' | 'stop' | 'focus' | 'remove'>
type MakeFrame = (videoId: string, seconds: number, tell: (news: News) => void) => Frame

const now = () => performance.now() / 1000

/**
 * The one player of the window. It is made at the first press and kept for every gist, also while none is open: Safari wants a press in
 * each new player, and a new address in a frame would be a step for the browser's "Back" (specs/006-video-player/research.md, R3).
 */
export class Player {
    readonly #video = shallowRef<Video | null>(null)
    readonly #playback = shallowRef<Playback>(closed)
    #frame: Frame | null = null
    /** Whether the frame knows of the open video. */
    #isTold = false
    #pausesSoon = false
    #turn = 0

    /** What has to happen before the player is told to play: YouTube wants it to be in sight then (research R12). */
    beforeStart: () => Promise<unknown> = () => nextTick()

    constructor(private readonly make: MakeFrame) {}

    get phase(): Phase {
        return this.#playback.value.phase
    }
    get time(): number | null {
        return this.#playback.value.time
    }

    isOpen(itemId: string | undefined): boolean {
        return this.#video.value !== null && this.#video.value.itemId === itemId
    }

    /** Where YouTube is opened: at the second that plays, or that was asked for. */
    second(itemId: string): number {
        const { time, askedFor } = this.#playback.value
        return this.isOpen(itemId) ? Math.floor(time ?? askedFor) : 0
    }

    play(video: Video, seconds: number, { takesFocus = false } = {}): void {
        if (this.isOpen(video.itemId)) {
            this.#playback.value = jumped(this.#playback.value, seconds, now())
        } else {
            this.close()
            this.#video.value = video
            this.#playback.value = opened(seconds)
            this.#isTold = false
        }
        this.#pausesSoon = false
        const turn = ++this.#turn
        void this.beforeStart().then(() => {
            if (turn !== this.#turn) return // pressed once more, or closed
            this.#start(video.videoId, seconds)
            if (takesFocus) this.#frame?.focus()
        })
    }

    #start(videoId: string, seconds: number): void {
        if (this.#frame === null) this.#frame = this.make(videoId, seconds, (news) => this.#hear(news))
        else if (this.#isTold) this.#frame.goTo(seconds)
        else this.#frame.play(videoId, seconds)
        this.#isTold = true
    }

    /** The video was opened on YouTube, and not two of them should speak. */
    pause(): void {
        if (this.phase === 'starting') this.#pausesSoon = true
        else if (this.phase === 'playing' || this.phase === 'paused') this.#frame?.pause()
    }

    close(): void {
        this.#turn++
        if (this.#video.value === null) return
        this.#video.value = null
        this.#playback.value = closed
        if (this.#frame?.hasAnswered) this.#frame.stop()
        else this.#removeFrame() // it would begin to play by itself, and cannot be told anything yet
    }

    /** The gist is left. */
    leave(): void {
        this.close()
    }

    /** Before its place leaves the document, where a frame loses what is in it. */
    remove(): void {
        this.leave()
        this.#removeFrame()
    }

    #removeFrame(): void {
        this.#frame?.remove()
        this.#frame = null
    }

    #hear(news: News): void {
        if (this.#video.value === null) {
            if (news.state === 'playing') this.#frame?.stop()
            return
        }
        this.#playback.value = told(this.#playback.value, news, now())
        if (this.phase === 'closed') this.close()
        else if (this.phase === 'playing' && this.#pausesSoon) {
            this.#pausesSoon = false
            this.#frame?.pause()
        }
    }
}

/** Where the player stands in the document. It never moves from there: a frame that is moved loads anew. */
let host: Element | null = null
export const standsIn = (place: Element): void => void (host = place)

export const player = new Player((videoId, seconds, tell) => new YouTube(host!, videoId, seconds, tell))
