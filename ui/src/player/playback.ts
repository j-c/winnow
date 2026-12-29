import type { News } from './youtube'

/*
 * What counts as playback, and where the video is: rules without a player and without a clock (specs/006-video-player/data-model.md).
 * All times are in seconds.
 */

export type Phase = 'closed' | 'starting' | 'playing' | 'paused' | 'refused' | 'failed'

export type Playback = {
    readonly phase: Phase
    /** Where the video is. Null until it really goes on: neither an advertisement nor a player that waits is at a key point. */
    readonly time: number | null
    /** The moment of the last press. */
    readonly askedFor: number
    /** For how long the video itself has played since it was opened. */
    readonly playedSeconds: number
    readonly speed: number
    /** Since when the player is on its way to `askedFor`. Until it is there, it may still say where it was. */
    readonly jumpedAt: number | null
    /** The last time that it said while it was playing, and when that was. */
    readonly last: { readonly time: number; readonly at: number } | null
    /** The last time that it said at all, when that was, and whether it played then. */
    readonly said: { readonly time: number; readonly at: number; readonly isPlaying: boolean } | null
    /** Whether the owner has moved the video since the message before, with the player's own controls (specs/007-marked-points, R2). */
    readonly isMoved: boolean
}

/** So long a player may take to get where it was sent. */
const longestJump = 3
/** A time is said a little later than it is measured, and not always equally late. */
const tolerance = 0.5
/** A player may stop just before the moment that was asked for, and that moment counts all the same. */
export const early = 0.5

export const closed: Playback = {
    phase: 'closed',
    time: null,
    askedFor: 0,
    playedSeconds: 0,
    speed: 1,
    jumpedAt: null,
    last: null,
    said: null,
    isMoved: false,
}

export const opened = (at: number): Playback => ({ ...closed, phase: 'starting', askedFor: at })

/** The owner has pressed another time of the open video. */
export const jumped = (playback: Playback, to: number, now: number): Playback => ({
    ...playback,
    askedFor: to,
    time: playback.time === null ? null : to,
    jumpedAt: now,
})

/** Whether the video can be at this time because it has played on for so many seconds since it was sent to `askedFor`. */
export const canHavePlayedTo = (
    { askedFor, speed }: Pick<Playback, 'askedFor' | 'speed'>,
    time: number,
    passed: number,
): boolean => time >= askedFor - tolerance && time <= askedFor + passed * speed + tolerance

export function told(playback: Playback, news: News, now: number): Playback {
    const { phase } = playback
    if (phase === 'closed' || phase === 'refused' || phase === 'failed') return playback
    if (news.problem) return { ...playback, phase: news.problem }
    if (news.state === 'ended') return closed
    const next = withState({ ...playback, speed: news.speed ?? playback.speed, isMoved: false }, news)
    return news.time === undefined ? next : withTime(next, news.time, now)
}

function withState(playback: Playback, { state }: News): Playback {
    if (state === undefined) return playback
    if (state === 'playing') return playback.phase === 'playing' ? playback : { ...playback, phase: 'playing' }
    // What is said next is not measured from here: it neither plays while it loads nor while it is paused.
    const still = { ...playback, last: null }
    return state === 'paused' && playback.phase === 'playing' ? { ...still, phase: 'paused' } : still
}

function withTime(playback: Playback, time: number, now: number): Playback {
    const { phase, askedFor, jumpedAt, last, said, speed } = playback
    if (phase === 'starting') return playback
    const passed = last === null ? 0 : now - last.at
    const isRunning = last !== null && time > last.time && time - last.time <= passed * speed + tolerance
    const isThere = jumpedAt === null || now - jumpedAt > longestJump || canHavePlayedTo(playback, time, now - jumpedAt)
    // While it is paused, no time passes in the video.
    const couldPlay = said?.isPlaying ? (now - said.at) * speed : 0
    const isMoved =
        said !== null && jumpedAt === null && (time < said.time - tolerance || time > said.time + couldPlay + tolerance)
    return {
        ...playback,
        time: playback.time === null && !isRunning ? null : isThere ? time : askedFor,
        jumpedAt: isThere ? null : jumpedAt,
        playedSeconds: playback.playedSeconds + (isRunning ? Math.min(passed, (time - last.time) / speed) : 0),
        last: phase === 'playing' ? { time, at: now } : null,
        said: { time, at: now, isPlaying: phase === 'playing' },
        isMoved,
    }
}
