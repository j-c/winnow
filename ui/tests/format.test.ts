import { describe, expect, it } from 'vitest'
import {
    buildName,
    captionNote,
    clock,
    found,
    languageName,
    markedParts,
    nameOf,
    reasons,
    reasonWords,
    statusWords,
    verdicts,
    verdictWord,
} from '../src/text/format'

describe('times', () => {
    it.each([
        [5, '0:05'],
        [65.9, '1:05'],
        [600, '10:00'],
        [3725, '1:02:05'],
        [36_000, '10:00:00'],
    ])('%d seconds read like a player', (seconds, words) => expect(clock(seconds)).toBe(words))
})

describe('languages', () => {
    it('have names, and a code that nobody knows stays as it is', () => {
        expect(languageName('de')).toBe('German')
        expect(languageName('en-GB')).toBe('English (United Kingdom)')
        expect(languageName('zz_not a language')).toBe('zz_not a language')
        expect(languageName('qqq')).toBe('qqq')
    })
})

describe('words', () => {
    it('name every status', () => {
        expect(statusWords('queued')).toBe('Waiting in line…')
        expect(statusWords('fetching_captions')).toBe('Reading the captions…')
        expect(statusWords('summarising')).toBe('Writing the gist…')
        expect(statusWords('done')).toBe('Done')
        expect(statusWords('failed')).toBe("Couldn't make a gist")
    })

    it('name every verdict', () => expect(verdicts.map(verdictWord)).toEqual(['Watch', 'Skim', 'Skip']))

    it('name the four reasons, in the order in which they are offered', () => {
        expect(reasons.map(reasonWords)).toEqual([
            'The gist was enough',
            'Needed the detail',
            'Not my interest',
            'Entertainment only',
        ])
    })

    it('call a video without a title by its link', () => {
        expect(nameOf({ title: 'A talk', url: 'https://www.youtube.com/watch?v=aaaaaaaaaaa' })).toBe('A talk')
        expect(nameOf({ title: null, url: 'https://www.youtube.com/watch?v=aaaaaaaaaaa' })).toBe(
            'https://www.youtube.com/watch?v=aaaaaaaaaaa',
        )
    })
})

describe('which Winnow this is', () => {
    const commit = '1a2b3c4d5e6f7a8b9c0d1a2b3c4d5e6f7a8b9c0d'

    it('is its version, or the start of its commit when it has none', () => {
        expect(buildName({ version: 'v1.2.3', commit })).toBe('Winnow v1.2.3')
        expect(buildName({ version: null, commit })).toBe('Winnow, build 1a2b3c4')
        expect(buildName({ version: null, commit: null })).toBeNull()
    })
})

describe('the note on captions', () => {
    it('is not there for captions that people wrote in the language of the gist', () => {
        expect(captionNote({ language: 'en-GB', kind: 'human' }, 'en')).toBeNull()
    })

    it('says when captions are automatic', () => {
        expect(captionNote({ language: 'en', kind: 'auto_generated' }, 'en')).toBe(
            'The captions were generated automatically by YouTube, so the gist may reflect recognition mistakes.',
        )
    })

    it('says when captions are in another language, also together with the other note', () => {
        expect(captionNote({ language: 'de', kind: 'human' }, 'en')).toBe(
            "The video's captions are in German; this gist is written in English, and quotes stay in the original.",
        )
        expect(captionNote({ language: 'de', kind: 'auto_generated' }, 'en')).toMatch(/automatically.* German/)
    })
})

describe('how many were found', () => {
    it.each([
        [3, 0, false, '3 gists'],
        [1, 12, false, '1 gist'],
        [3, 12, true, '3 gists, 12 with a similar spelling'],
        [0, 12, true, '12 gists with a similar spelling'],
        [0, 1, false, '1 gist with a similar spelling'],
        [0, 0, false, '0 gists'],
        [1234, 0, false, '1,234 gists'],
    ])('%i and %i similar ones', (exact, similar, showsSimilar, words) => {
        expect(found({ exact, similar }, showsSimilar)).toBe(words)
    })
})

describe('the line that says why something was found', () => {
    const parts = (text: string, ...marks: [number, number][]) =>
        markedParts({ in: 'quote', text, marks: marks.map(([start, length]) => ({ start, length })) })
            .map((part) => (part.isMarked ? `[${part.text}]` : part.text))
            .join('|')

    it('is cut at the found words and loses nothing', () => {
        expect(parts('With rye and oats', [5, 3])).toBe('With |[rye]| and oats')
        expect(parts('Rye, oats', [0, 3], [5, 4])).toBe('[Rye]|, |[oats]')
        expect(parts('🍞 rye', [3, 3])).toBe('🍞 |[rye]')
        expect(parts('nothing marked')).toBe('nothing marked')
    })
})
