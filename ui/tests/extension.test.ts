import { afterEach, describe, expect, it, vi } from 'vitest'
import type { components } from '../src/api/schema'
import links from '../../tests/Fixtures/youtube-links.json'
import { add, addressIn, linkPatterns, look, permissionFor, videoIn } from '../extension/winnow.js'

const winnow = 'https://winnow.example.com'
const video = 'https://www.youtube.com/watch?v=aqz-KE-bpKQ'

type Asked = { address: string; init: RequestInit }

/** Answers one request after the other. What is no answer fails, as when nobody is there. */
function answering(...answers: (Response | 'nobody')[]) {
    const asked: Asked[] = []
    const ask = (async (address: string, init: RequestInit) => {
        asked.push({ address, init })
        const answer = answers.shift()
        if (!(answer instanceof Response)) throw new TypeError('Failed to fetch')
        return answer
    }) as typeof fetch
    return { ask, asked }
}

const json = (status: number, body: unknown) => new Response(JSON.stringify(body), { status })
const problem = (status: number, code: string) => json(status, { type: `urn:winnow:problem:${code}`, code })
type Schemas = components['schemas']
const taken = (duplicate: boolean, id: string) => {
    const item: Pick<Schemas['ItemSummary'], 'id'> = { id }
    const body: Omit<Schemas['SubmitResult'], 'item'> & { item: typeof item } = { duplicate, item }
    return json(duplicate ? 200 : 202, body)
}
const open = () => json(200, { signedIn: false, csrfToken: null })
const signedIn = () => json(200, { signedIn: true, csrfToken: 'the-token' })
const page = (status = 200) => new Response('<title>Sign in</title>', { status })
/** What a browser gives for a redirect that is not followed. */
const redirect = () => Object.defineProperty(new Response(null), 'status', { value: 0 })

afterEach(() => vi.useRealTimers())

describe('which links lead to a video', () => {
    it.each(links.videos)('$link', ({ link, id }) => expect(videoIn(link)).toBe(id))
    it.each(links.others)('not “%s”', (link) => expect(videoIn(link)).toBeNull())
    it('not nothing, and not something endless', () => {
        expect(videoIn(undefined)).toBeNull()
        expect(videoIn(video + '&x=' + 'x'.repeat(2048))).toBeNull()
    })
})

describe('which links get an entry in the right-click menu', () => {
    /** As Chrome reads a pattern: `*` stands for anything, and everything else for itself. */
    const hasEntry = (link: string) =>
        linkPatterns.some((pattern) => {
            const [, host, rest] = /^\*:\/\/([^/]+)(\/.*)$/.exec(pattern)!
            const path = rest!.replace(/[.?+^$()[\]{}|\\]/g, '\\$&').replaceAll('*', '.*')
            return new RegExp(`^https?://${host!.replaceAll('.', '\\.')}${path}$`).test(link)
        })

    it.each(links.videos)('$link', ({ link }) => {
        const trimmed = link.trim()
        expect(hasEntry(new URL(trimmed.includes('://') ? trimmed : `https://${trimmed}`).href)).toBe(true)
    })
    it('of the others only what looks like a video, and is found out later', () => {
        expect(links.others.filter(hasEntry)).toEqual([
            'https://www.youtube.com/watch?v=short',
            'https://www.youtube.com/watch?v=dQw4w9WgXcQextra',
            'https://www.youtube.com/watch?v=dQw4w9WgX!Q',
            'https://youtu.be/',
        ])
    })
})

describe('the address of Winnow', () => {
    it.each([
        ['winnow.example.com', winnow],
        ['  winnow.example.com/items/01ABC?x=1#y ', winnow],
        ['https://WINNOW.example.com/', winnow],
        ['http://winnow.example.com:8080/', 'http://winnow.example.com:8080'],
        ['localhost:8080', 'https://localhost:8080'],
        ['http://[::1]:8080', 'http://[::1]:8080'],
    ])('%s', (entered, kept) => expect(addressIn(entered)).toBe(kept))
    it.each([
        '',
        '  ',
        'two words',
        'https://',
        'ftp://winnow.example.com',
        'mailto:me@example.com',
        'javascript:alert(1)',
    ])('not “%s”', (entered) => expect(addressIn(entered)).toBeNull())
    it('asks the browser for that host alone', () => {
        expect(permissionFor(winnow)).toBe('https://winnow.example.com/*')
        expect(permissionFor('http://winnow.example.com:8080')).toBe('http://winnow.example.com/*')
    })
})

describe('adding', () => {
    it('sends the link of the video and nothing else', async () => {
        const { ask, asked } = answering(open(), taken(false, '01NEW'))

        const outcome = await add(winnow, 'https://youtu.be/aqz-KE-bpKQ?si=tracking&t=42', ask)

        expect(outcome).toEqual({ state: 'added', address: winnow, link: video, page: `${winnow}/items/01NEW` })
        expect(asked.map((a) => a.address)).toEqual([`${winnow}/api/v1/session`, `${winnow}/api/v1/items`])
        expect(asked[1]!.init).toMatchObject({
            method: 'POST',
            body: JSON.stringify({ url: video }),
            headers: { 'Content-Type': 'application/json' },
        })
        expect(asked[1]!.init.headers).not.toHaveProperty('RequestVerificationToken')
        for (const { init } of asked) {
            expect(init).toMatchObject({ credentials: 'include', redirect: 'manual', cache: 'no-store' })
        }
    })

    it('sends the token of the session', async () => {
        const { ask, asked } = answering(signedIn(), taken(true, '01OLD'))

        expect(await add(winnow, video, ask)).toMatchObject({ state: 'there', page: `${winnow}/items/01OLD` })
        expect(asked[1]!.init.headers).toMatchObject({ RequestVerificationToken: 'the-token' })
    })

    it.each(['https://www.youtube.com/', 'https://www.youtube.com/@somechannel', 'chrome://settings', undefined])(
        'asks nobody about %s',
        async (link) => {
            const { ask, asked } = answering()

            expect(await add(winnow, link, ask)).toEqual({ state: 'no-video' })
            expect(asked).toEqual([])
        },
    )

    const byHand = `${winnow}/add?url=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3Daqz-KE-bpKQ`
    it.each<[string, (Response | 'nobody')[], object]>([
        ['no session', [problem(401, 'unauthenticated')], { state: 'sign-in', page: byHand }],
        [
            'a session that ends in between',
            [signedIn(), problem(401, 'unauthenticated')],
            { state: 'sign-in', page: byHand },
        ],
        ['a redirect', [redirect()], { state: 'something-else', page: byHand }],
        ['a redirect in between', [open(), redirect()], { state: 'something-else', page: byHand }],
        ['a page', [page()], { state: 'something-else', page: byHand }],
        ['a page that says 401', [page(401)], { state: 'something-else', page: byHand }],
        ['the answer of another program', [json(200, { ok: true })], { state: 'something-else', page: byHand }],
        ['something added elsewhere', [open(), json(200, { ok: true })], { state: 'something-else', page: byHand }],
        ['nobody', ['nobody'], { state: 'unreachable' }],
        ['nobody any more', [open(), 'nobody'], { state: 'unreachable' }],
        ['an error', [open(), page(500)], { state: 'failed', status: 500 }],
        ['a refusal', [signedIn(), problem(400, 'csrf_failed')], { state: 'failed', status: 400 }],
    ])('says what became of it: %s', async (_, answers, expected) => {
        expect(await add(winnow, video, answering(...answers).ask)).toEqual({
            address: winnow,
            link: video,
            ...expected,
        })
    })

    it('believes Winnow when it says that this is no video', async () => {
        const { ask } = answering(open(), problem(400, 'invalid_url'))

        expect(await add(winnow, video, ask)).toEqual({ state: 'no-video' })
    })

    it('gives up after ten seconds, also in the middle of an answer', async () => {
        vi.useFakeTimers()
        const never = (signal: AbortSignal) =>
            new Promise<never>((_, reject) => signal.addEventListener('abort', () => reject(signal.reason)))
        const silent = ((_: string, init: RequestInit) => never(init.signal!)) as typeof fetch
        const stuck = (async (_: string, init: RequestInit) => ({
            status: 200,
            text: () => never(init.signal!),
        })) as unknown as typeof fetch

        for (const ask of [silent, stuck]) {
            const outcome = vi.fn()
            void add(winnow, video, ask).then(outcome)
            await vi.advanceTimersByTimeAsync(9_900)
            expect(outcome).not.toHaveBeenCalled()
            await vi.advanceTimersByTimeAsync(200)
            expect(outcome).toHaveBeenCalledWith({ state: 'unreachable', address: winnow, link: video })
        }
        expect(vi.getTimerCount()).toBe(0)
    })
})

describe('who is at an address', () => {
    it.each<[string, Response | 'nobody', object]>([
        ['Winnow without protection', open(), { is: 'ready', token: null }],
        ['Winnow with a session', signedIn(), { is: 'ready', token: 'the-token' }],
        ['Winnow without a session', problem(401, 'unauthenticated'), { is: 'sign-in' }],
        ['a sign-in in front of it', redirect(), { is: 'something-else' }],
        ['another website', page(), { is: 'something-else' }],
        ['nobody', 'nobody', { is: 'unreachable' }],
    ])('%s', async (_, answer, expected) => expect(await look(winnow, answering(answer).ask)).toEqual(expected))
})
