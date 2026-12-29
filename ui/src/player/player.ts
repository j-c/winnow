import { nextTick, shallowRef } from 'vue'
import { type Part, partAt } from './marked'
import { canHavePlayedTo, closed, jumped, opened, type Phase, type Playback, told } from './playback'
import { type News, type State, YouTube } from './youtube'

export type Video = { itemId: string; videoId: string }
export type Frame = Pick<YouTube, 'hasAnswered' | 'play' | 'goTo' | 'pause' | 'stop' | 'focus' | 'remove'>
type MakeFrame = (videoId: string, seconds: number, tell: (news: News) => void) => Frame
/** When a video counts as watched: after more than so many seconds of playback. Null as long as Winnow has not said it. */
export type Watched = { after: () => number | null; set: (itemId: string) => unknown }

const now = () => performance.now() / 1000

/** So long a player may stay silent after the press, and so long it may do nothing after its first word (research R7). In milliseconds. */
const longestSilence = 10_000
const longestWait = 4_000

/** For so long "Previous" leads to the marked part before, and not to the beginning of the one that plays. In seconds. */
const beginning = 3

/** What is known of a player that shall play: whether it has said a word since the press, and why it may not have begun. */
type Start = {
    readonly hasSpoken: boolean
    readonly state?: State
    readonly isBlocked: boolean
    readonly isLate: boolean
}
const pressed: Start = { hasSpoken: false, isBlocked: false, isLate: false }

/**
 * The one player of the window. It is made at the first press and kept for every gist, also while none is open: Safari wants a press in
 * each new player, and a new address in a frame would be a step for the browser's "Back" (specs/006-video-player/research.md, R3).
 */
export class Player {
    readonly #video = shallowRef<Video | null>(null)
    readonly #playback = shallowRef<Playback>(closed)
    readonly #start = shallowRef<Start>(pressed)
    /** Its times lead to YouTube, also after the message was closed. */
    readonly #refusedItemId = shallowRef<string | null>(null)
    /** The marked part that plays; null for the whole video (specs/007-marked-points/data-model.md, "Way of playing"). */
    readonly #part = shallowRef<Part | null>(null)
    /** Whether the video has been in that part. Until then the player may still say where it was, also for longer than 006 waits for it. */
    readonly #hasBegun = shallowRef(false)
    /** When the player was last sent somewhere. */
    #sentAt = 0
    readonly #presses = shallowRef(0)
    #limit: ReturnType<typeof setTimeout> | undefined
    #frame: Frame | null = null
    /** Whether the frame knows of the open video. */
    #isTold = false
    #pausesSoon = false
    #isWatched = false
    #turn = 0

    /** What has to happen before the player is told to play: YouTube wants it to be in sight then (research R12). */
    beforeStart: () => Promise<unknown> = () => nextTick()

    /** Comes from the page as well, so that nothing here needs the API. */
    watched: Watched = { after: () => null, set: () => {} }

    /** The marked parts of the open gist, in the order of the video. They come from the page too, so that nothing here needs to know a gist. */
    parts: () => readonly Part[] = () => []

    constructor(private readonly make: MakeFrame) {}

    get phase(): Phase {
        return this.#playback.value.phase
    }
    /** Where the video is. On its way to a marked part it counts as there, however long that takes. */
    get time(): number | null {
        const { time, askedFor } = this.#playback.value
        return time !== null && this.#part.value !== null && !this.#hasBegun.value ? askedFor : time
    }

    get part(): Part | null {
        return this.#part.value
    }
    /** Which of the marked parts it is, or -1. */
    get partNumber(): number {
        const part = this.#part.value
        return part === null ? -1 : this.parts().findIndex(({ start }) => start === part.start)
    }

    /** Counts how often the owner has sent the video somewhere. Winnow itself, which goes on to the next part, does not count. */
    get presses(): number {
        return this.#presses.value
    }

    /** Why there is a message instead of the player. */
    get problem(): 'refused' | 'failed' | 'silent' | null {
        const { phase } = this
        if (phase !== 'refused' && phase !== 'failed') return null
        return phase === 'failed' && !this.#start.value.hasSpoken ? 'silent' : phase
    }
    /** It is there, and only a press in the player itself makes it play. Safari wants that for the first video. */
    get needsPress(): boolean {
        const { isBlocked, isLate, state } = this.#start.value
        return this.phase === 'starting' && (isBlocked || (isLate && state !== 'loading'))
    }
    /** YouTube does not play the video of this gist in Winnow. */
    isRefused(itemId: string): boolean {
        return this.#refusedItemId.value === itemId
    }

    isOpen(itemId: string | undefined): boolean {
        return this.#video.value !== null && this.#video.value.itemId === itemId
    }

    /** Where YouTube is opened: at the second that plays, or that was asked for. */
    second(itemId: string): number {
        return this.isOpen(itemId) ? Math.floor(this.#moment) : 0
    }

    /** Plays from this moment on: the whole video, or only the marked points when these play already and the moment lies in one of them. */
    play(video: Video, seconds: number, options?: { takesFocus?: boolean }): void {
        const isInParts = this.isOpen(video.itemId) && this.#part.value !== null
        this.#send(video, seconds, isInParts ? this.#partAt(seconds) : null, options)
    }

    /** Plays one marked part after the other, from the first one on. */
    playMarked(video: Video, options?: { takesFocus?: boolean }): void {
        const first = this.parts()[0]
        if (first) this.#send(video, first.start, first, options)
    }

    /** The whole video, from where it is on. Nothing is told to the player. */
    toWhole(): void {
        this.#part.value = null
    }

    /** Only the marked points, from where it is on. Between two of them the next one begins, and after the last one the first. */
    toMarked(): void {
        if (this.#video.value === null || this.#part.value !== null) return
        const { time, jumpedAt } = this.#playback.value
        const here = this.#partAt(this.#moment)
        if (here === null) return this.#begin(this.parts().find(({ start }) => start > this.#moment) ?? this.parts()[0])
        this.#part.value = here
        this.#hasBegun.value = time !== null && jumpedAt === null
    }

    next(): void {
        if (this.#part.value !== null) this.#begin(this.parts()[this.partNumber + 1])
    }

    /** Begins the part again, or the one before when this one has only just begun, like the "back" of any player of music. */
    previous(): void {
        const part = this.#part.value
        if (part === null) return
        const isEarly = this.#moment - part.start <= beginning
        this.#begin((isEarly && this.parts()[this.partNumber - 1]) || part)
    }

    #begin(part: Part | undefined): void {
        if (this.#video.value !== null && part) this.#send(this.#video.value, part.start, part)
    }

    /** The open gist has got other marks, or none. The player is not told: the one that plays goes on, or else the whole video. */
    partsChanged(): void {
        if (this.#part.value !== null) this.#part.value = this.#partAt(this.#moment)
    }

    /** Where the video is, or where it is on its way to. */
    get #moment(): number {
        return this.time ?? this.#playback.value.askedFor
    }

    #partAt(time: number): Part | null {
        const parts = this.parts()
        return parts[partAt(parts, time)] ?? null
    }

    #send(video: Video, seconds: number, part: Part | null, { takesFocus = false } = {}): void {
        if (this.isOpen(video.itemId) && this.problem === null) {
            this.#playback.value = jumped(this.#playback.value, seconds, now())
        } else {
            if (!this.isOpen(video.itemId)) this.close()
            this.#video.value = video
            this.#start.value = pressed
            this.#playback.value = opened(seconds)
            this.#isTold = false
            this.#isWatched = false
            this.#limitTo(longestSilence, () => this.#fail())
        }
        this.#isSentTo(part)
        this.#presses.value++
        this.#pausesSoon = false
        const turn = ++this.#turn
        void this.beforeStart().then(() => {
            if (turn !== this.#turn) return // pressed once more, or closed
            this.#tell(video.videoId, seconds)
            if (takesFocus) this.#frame?.focus()
        })
    }

    #isSentTo(part: Part | null): void {
        this.#part.value = part
        this.#hasBegun.value = false
        this.#sentAt = now()
    }

    /** After a failure, from where it was, and as it was. */
    tryAgain(): void {
        const video = this.#video.value
        if (video !== null) this.#send(video, this.second(video.itemId), this.#part.value, { takesFocus: true })
    }

    #tell(videoId: string, seconds: number): void {
        if (this.#frame === null) this.#frame = this.make(videoId, seconds, (news) => this.#hear(news))
        else if (this.#isTold) this.#frame.goTo(seconds)
        else this.#frame.play(videoId, seconds)
        this.#isTold = true
    }

    /** The video was opened on YouTube, and not two of them should speak. */
    pause(): void {
        if (this.phase === 'starting') this.#pausesSoon = !this.needsPress
        else if (this.phase === 'playing' || this.phase === 'paused') this.#frame?.pause()
    }

    close(): void {
        this.#turn++
        clearTimeout(this.#limit)
        if (this.#video.value === null) return
        this.#video.value = null
        this.#part.value = null
        this.#playback.value = closed
        if (this.#frame?.hasAnswered) this.#frame.stop()
        else this.#removeFrame() // it would begin to play by itself, and cannot be told anything yet
    }

    /** The gist is left. */
    leave(): void {
        this.close()
        this.#refusedItemId.value = null
    }

    /** Before its place leaves the document, where a frame loses what is in it. */
    remove(): void {
        this.leave()
        this.#removeFrame()
    }

    #limitTo(time: number, act: () => void): void {
        clearTimeout(this.#limit)
        this.#limit = setTimeout(act, time)
    }

    /** Whatever it may still do, the owner has been told that it does not play. */
    #fail(): void {
        this.#playback.value = { ...this.#playback.value, phase: 'failed' }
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
        if (this.phase === 'starting') this.#hearStarting(news)
        this.#playback.value = told(this.#playback.value, news, now())
        const { phase } = this
        if (phase !== 'starting') clearTimeout(this.#limit)
        if (phase === 'closed') this.close()
        else if (phase === 'refused') this.#refusedItemId.value = this.#video.value.itemId
        else if (phase === 'failed') this.#removeFrame()
        else if (phase === 'playing' && this.#pausesSoon) {
            this.#pausesSoon = false
            this.#frame?.pause()
        }
        this.#countAsWatched()
        this.#keepToParts()
    }

    /**
     * While only the marked points play: which one the video is in, whether the owner has moved it out of them, or whether one is over. Nothing
     * is decided while the player is on its way (specs/007-marked-points/research.md, R2).
     */
    #keepToParts(): void {
        const playback = this.#playback.value
        const { phase, time, jumpedAt, isMoved } = playback
        if (this.#part.value === null || time === null || jumpedAt !== null) return
        const here = this.#partAt(time)
        if (here !== null) {
            this.#part.value = here
            this.#hasBegun.value = true
            return
        }
        const hasBegun = this.#hasBegun.value
        // Nothing may have been said until a short one was over.
        const isMissed = !hasBegun && canHavePlayedTo(playback, time, now() - this.#sentAt)
        if (isMoved && !isMissed) this.#part.value = null
        else if (phase === 'playing' && (hasBegun || isMissed)) this.#goOnAfter(time)
    }

    /** One part is over. This is the only move that the owner has not asked for, so it neither scrolls nor takes the focus (007 FR-007). */
    #goOnAfter(time: number): void {
        const next = this.parts().find(({ start }) => start > time)
        if (!next) return this.close()
        this.#playback.value = jumped(this.#playback.value, next.start, now())
        this.#isSentTo(next)
        this.#frame?.goTo(next.start)
    }

    /** Once for each opening. How much was played stays in the page. */
    #countAsWatched(): void {
        const after = this.watched.after()
        if (this.#video.value === null || this.#isWatched || after === null) return
        if (this.#playback.value.playedSeconds <= after) return
        this.#isWatched = true
        this.watched.set(this.#video.value.itemId)
    }

    #hearStarting({ state, isBlocked }: News): void {
        const start = this.#start.value
        if (!start.hasSpoken)
            this.#limitTo(longestWait, () => (this.#start.value = { ...this.#start.value, isLate: true }))
        this.#start.value = {
            ...start,
            hasSpoken: true,
            ...(state !== undefined && { state }),
            isBlocked: start.isBlocked || isBlocked === true,
        }
    }
}

/** Where the player stands in the document. It never moves from there: a frame that is moved loads anew. */
let host: Element | null = null
export const standsIn = (place: Element): void => void (host = place)

export const player = new Player((videoId, seconds, tell) => new YouTube(host!, videoId, seconds, tell))
