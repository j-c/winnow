import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { Client, Problem } from '../src/api/client'

type Answer = Response | Error | (() => Response)

const json = (body: unknown, status = 200) =>
    new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } })
const problem = (status: number, code: string, detail?: string) =>
    new Response(JSON.stringify({ status, code, title: 'A title', detail }), {
        status,
        headers: { 'content-type': 'application/problem+json' },
    })

/** What was asked, as "GET /path", with the token when there was one. */
let asked: string[]
let answers: Record<string, Answer[]>

beforeEach(() => {
    asked = []
    answers = {}
    vi.stubGlobal('fetch', async (path: string, request: RequestInit) => {
        const token = new Headers(request.headers).get('RequestVerificationToken')
        const name = `${request.method} ${path.replace('/api/v1', '')}`
        asked.push(token === null ? name : `${name} with ${token}`)
        const answer = answers[name]?.shift()
        if (answer === undefined) throw new Error(`Nobody expected ${name}`)
        if (answer instanceof Error) throw answer
        return typeof answer === 'function' ? answer() : answer
    })
})
afterEach(() => vi.unstubAllGlobals())

const refused = async (call: Promise<unknown>): Promise<Problem> => {
    const reason: unknown = await call.then(
        () => null,
        (e: unknown) => e,
    )
    expect(reason).toBeInstanceOf(Problem)
    return reason as Problem
}

describe('calls', () => {
    it('read data, and read nothing from an answer without content', async () => {
        answers['GET /items/a'] = [json({ id: 'a' })]
        answers['GET /session'] = [json({ signedIn: false, csrfToken: null })]
        answers['DELETE /items/a'] = [new Response(null, { status: 204 })]
        const client = new Client()

        expect(await client.call('GET', '/items/a')).toEqual({ id: 'a' })
        expect(await client.call('DELETE', '/items/a')).toBeUndefined()
        expect(asked).toEqual(['GET /items/a', 'GET /session', 'DELETE /items/a'])
    })

    it('give up when no answer comes, and say that Winnow cannot be reached', async () => {
        vi.spyOn(AbortSignal, 'timeout').mockReturnValueOnce(AbortSignal.abort(new DOMException('', 'TimeoutError')))
        vi.stubGlobal('fetch', async (_: string, { signal }: RequestInit) => signal!.throwIfAborted())

        expect(await refused(new Client().call('GET', '/items/a'))).toMatchObject({
            status: 0,
            message: 'Winnow cannot be reached.',
        })
    })

    it('give the reason of a refusal in the words of the server', async () => {
        answers['GET /items/a'] = [problem(404, 'not_found'), problem(400, 'invalid_url', 'That is no link.')]
        const client = new Client()

        expect(await refused(client.call('GET', '/items/a'))).toMatchObject({
            status: 404,
            code: 'not_found',
            message: 'A title',
        })
        expect(await refused(client.call('GET', '/items/a'))).toMatchObject({
            code: 'invalid_url',
            message: 'That is no link.',
        })
    })

    it('say in plain words when Winnow cannot be reached or something else answered', async () => {
        answers['GET /items/a'] = [
            new TypeError('fetch failed'),
            new Response('<h1>Bad gateway</h1>', { status: 502, headers: { 'content-type': 'text/html' } }),
            new Response('<h1>Another sign-in</h1>', { status: 200, headers: { 'content-type': 'text/html' } }),
        ]
        const client = new Client()

        expect(await refused(client.call('GET', '/items/a'))).toMatchObject({
            status: 0,
            message: 'Winnow cannot be reached.',
        })
        expect(await refused(client.call('GET', '/items/a'))).toMatchObject({
            status: 502,
            message: 'Winnow cannot be reached.',
        })
        expect(await refused(client.call('GET', '/items/a'))).toMatchObject({
            status: 0,
            message: 'Winnow cannot be reached.',
        })
    })

    it('that were given up are not a problem to report', async () => {
        answers['GET /items/a'] = [new DOMException('Given up', 'AbortError')]

        await expect(new Client().call('GET', '/items/a')).rejects.toMatchObject({ name: 'AbortError' })
    })
})

describe('the token', () => {
    it('is read once and sent with every change', async () => {
        answers['GET /session'] = [json({ signedIn: true, csrfToken: 'one' })]
        answers['PUT /a'] = [json({}), json({})]
        const client = new Client()

        await client.call('PUT', '/a', {})
        await client.call('PUT', '/a', {})

        expect(asked).toEqual(['GET /session', 'PUT /a with one', 'PUT /a with one'])
    })

    it('is read again once when a change was refused because of it', async () => {
        answers['GET /session'] = [
            json({ signedIn: true, csrfToken: 'old' }),
            json({ signedIn: true, csrfToken: 'new' }),
        ]
        answers['PUT /a'] = [problem(400, 'csrf_failed'), json({ saved: true })]

        expect(await new Client().call('PUT', '/a', {})).toEqual({ saved: true })
        expect(asked).toEqual(['GET /session', 'PUT /a with old', 'GET /session', 'PUT /a with new'])
    })

    it('that is refused twice is a problem', async () => {
        answers['GET /session'] = [
            json({ signedIn: true, csrfToken: 'old' }),
            json({ signedIn: true, csrfToken: 'new' }),
        ]
        answers['PUT /a'] = [problem(400, 'csrf_failed'), problem(400, 'csrf_failed')]

        expect((await refused(new Client().call('PUT', '/a', {}))).code).toBe('csrf_failed')
    })

    it('that could not be read is asked for again with the next change', async () => {
        answers['GET /session'] = [new TypeError('fetch failed'), json({ signedIn: true, csrfToken: 'one' })]
        answers['PUT /a'] = [json({})]
        const client = new Client()

        expect((await refused(client.call('PUT', '/a', {}))).status).toBe(0)
        await client.call('PUT', '/a', {})

        expect(asked).toEqual(['GET /session', 'GET /session', 'PUT /a with one'])
    })
})

describe('a session that has ended', () => {
    it('is told, whichever call notices it, and the token is read again after signing in', async () => {
        answers['GET /session'] = [
            json({ signedIn: true, csrfToken: 'old' }),
            json({ signedIn: true, csrfToken: 'new' }),
        ]
        answers['PUT /a'] = [problem(401, 'unauthenticated'), json({})]
        const client = new Client()
        const told = vi.fn()
        client.onSignedOut = told

        expect((await refused(client.call('PUT', '/a', {}))).status).toBe(401)
        expect(told).toHaveBeenCalledOnce()

        await client.call('PUT', '/a', {})
        expect(asked.at(-1)).toBe('PUT /a with new')
    })
})
