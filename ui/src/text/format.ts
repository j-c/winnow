import type { Captions, FoundCount, FoundMatch, RatingReason, Session, Status, Verdict, Video } from '../api/types'

/** 65 → "1:05", 3725 → "1:02:05". */
export function clock(seconds: number): string {
    const total = Math.floor(seconds)
    const two = (n: number) => String(n).padStart(2, '0')
    const minutes = Math.floor(total / 60)
    return minutes >= 60
        ? `${Math.floor(minutes / 60)}:${two(minutes % 60)}:${two(total % 60)}`
        : `${minutes}:${two(total % 60)}`
}

const languages = new Intl.DisplayNames(['en'], { type: 'language', languageDisplay: 'standard' })

/** "de" → "German". A code that nobody knows stays as it is. */
export function languageName(code: string): string {
    try {
        return languages.of(code) ?? code
    } catch {
        return code
    }
}

const statuses: Record<Status, string> = {
    queued: 'Waiting in line…',
    fetching_captions: 'Reading the captions…',
    summarising: 'Writing the gist…',
    done: 'Done',
    failed: "Couldn't make a gist",
}
export const statusWords = (status: Status): string => statuses[status]

export const verdicts = ['watch', 'skim', 'skip'] as const satisfies readonly Verdict[]
const verdictWords: Record<Verdict, string> = { watch: 'Watch', skim: 'Skim', skip: 'Skip' }
export const verdictWord = (verdict: Verdict): string => verdictWords[verdict]

const reasonNames: Record<RatingReason, string> = {
    gist_was_enough: 'The gist was enough',
    needed_the_detail: 'Needed the detail',
    not_my_interest: 'Not my interest',
    entertainment_only: 'Entertainment only',
}
export const reasons = Object.keys(reasonNames) as RatingReason[]
export const reasonWords = (reason: RatingReason): string => reasonNames[reason]

/** A video has no title before its details are known, and never gets one when they cannot be read. */
export const nameOf = (video: Pick<Video, 'title' | 'url'>): string => video.title ?? video.url

export const transcriptTitle = ({ language, kind }: Captions): string =>
    `Transcript (${languageName(language)}, ${kind === 'human' ? 'written by people' : 'auto-generated'})`

/** Says when the captions were machine-made or in another language than the gist (spec 001, FR-016). */
export function captionNote(captions: Captions, gistLanguage: string): string | null {
    const notes: string[] = []
    if (captions.kind === 'auto_generated') {
        notes.push(
            'The captions were generated automatically by YouTube, so the gist may reflect recognition mistakes.',
        )
    }
    const main = (code: string) => code.split('-')[0]!.toLowerCase()
    if (main(captions.language) !== main(gistLanguage)) {
        notes.push(
            `The video's captions are in ${languageName(captions.language)}; this gist is written in ` +
                `${languageName(gistLanguage)}, and quotes stay in the original.`,
        )
    }
    return notes.length === 0 ? null : notes.join(' ')
}

/** An image gets its version after it was built. One from between two versions has only its commit, here as short as Git writes it. */
export const buildName = ({ version, commit }: Pick<Session, 'version' | 'commit'>): string | null =>
    version ? `Winnow ${version}` : commit ? `Winnow, build ${commit.slice(0, 7)}` : null

export const count = (n: number, what: string): string => `${number(n)} ${n === 1 ? what : `${what}s`}`
export const number = (n: number): string => n.toLocaleString('en-US')

/** The text of the line that says why something was found, cut where a found word begins and ends. */
export function markedParts({ text, marks }: FoundMatch): { text: string; isMarked: boolean }[] {
    const parts = marks.flatMap(({ start, length }, n) => [
        { text: text.slice(n === 0 ? 0 : marks[n - 1]!.start + marks[n - 1]!.length, start), isMarked: false },
        { text: text.slice(start, start + length), isMarked: true },
    ])
    const last = marks.at(-1)
    return [...parts, { text: text.slice(last ? last.start + last.length : 0), isMarked: false }].filter(
        (part) => part.text,
    )
}

/** How many gists a search has found (specs/009-library-search/contracts/ui.md, "The number"). */
export function found({ exact, similar }: FoundCount, showsSimilar: boolean): string {
    if (exact === 0 && similar > 0) return `${count(similar, 'gist')} with a similar spelling`
    return showsSimilar && similar > 0
        ? `${count(exact, 'gist')}, ${number(similar)} with a similar spelling`
        : count(exact, 'gist')
}

/** When something happened, in the time of the reader's device: "24 December 2026, 14:05". */
export function moment(at: string): string {
    const time = new Date(at)
    const day = time.toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })
    return `${day}, ${time.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })}`
}
