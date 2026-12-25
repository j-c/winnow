import type { Session } from './types'

export type * from './types'

type Method = 'GET' | 'POST' | 'PUT' | 'DELETE'
type Options = {
    signal?: AbortSignal
    /** The request is finished even when the page goes to the background, as it does when a phone opens its YouTube app. */
    keepalive?: boolean
}

const unreachable = 'Winnow cannot be reached.'

/** Over a connection that was lost without a word, an answer would never come. Winnow answers at once: what takes long, it does later. */
const patience = 30_000

/** Why a call failed, in words for the owner. `status` is 0 when nothing of Winnow answered. */
export class Problem extends Error {
    constructor(
        readonly status: number,
        readonly code: string,
        message: string,
    ) {
        super(message)
    }
}

/**
 * All calls of the HTTP API. A change needs the token of the session, which is read once, and again when it was refused: it changes with
 * every sign-in, also in another tab.
 */
export class Client {
    onSignedOut: () => void = () => {}
    #session: Promise<Session> | null = null

    session(): Promise<Session> {
        this.#session ??= this.#send<Session>('GET', '/session', undefined, {}, null).catch((reason: unknown) => {
            this.#session = null
            throw reason
        })
        return this.#session
    }

    /** Asks again, for example after a lost connection, whether there still is a session. */
    checkSession(): Promise<Session> {
        this.#session = null
        return this.session()
    }

    async call<T = void>(method: Method, path: string, body?: unknown, options: Options = {}): Promise<T> {
        if (method === 'GET') {
            return this.#send<T>(method, path, body, options, null)
        }
        try {
            return await this.#send<T>(method, path, body, options, (await this.session()).csrfToken)
        } catch (reason) {
            if (!(reason instanceof Problem && reason.code === 'csrf_failed')) {
                throw reason
            }
            return this.#send<T>(method, path, body, options, (await this.checkSession()).csrfToken)
        }
    }

    async #send<T>(
        method: Method,
        path: string,
        body: unknown,
        options: Options,
        token: string | null | undefined,
    ): Promise<T> {
        const headers: Record<string, string> = {}
        if (body !== undefined) headers['content-type'] = 'application/json'
        if (token) headers['RequestVerificationToken'] = token
        let answer: Response
        try {
            const signals = [AbortSignal.timeout(patience), ...(options.signal ? [options.signal] : [])]
            const signal = AbortSignal.any(signals)
            answer = await fetch(`/api/v1${path}`, { method, headers, body: JSON.stringify(body), ...options, signal })
        } catch (reason) {
            if (reason instanceof DOMException && reason.name === 'AbortError') throw reason
            throw new Problem(0, 'unreachable', unreachable)
        }
        if (answer.status === 204) return undefined as T
        const isJson = /\bjson\b/.test(answer.headers.get('content-type') ?? '')
        const content: unknown = isJson ? await answer.json().catch(() => null) : null
        if (answer.ok && content !== null) return content as T
        if (answer.status === 401) {
            this.#session = null
            this.onSignedOut()
        }
        throw problemOf(answer.status, content)
    }
}

function problemOf(status: number, content: unknown): Problem {
    const { code, title, detail } = (content ?? {}) as { code?: string; title?: string; detail?: string }
    if (detail || title) return new Problem(status, code ?? '', detail ?? title!)
    // A proxy or another page answered, and not Winnow.
    if (status < 400 || status >= 500) return new Problem(status < 400 ? 0 : status, 'unreachable', unreachable)
    return new Problem(status, '', `Winnow answered with an error (${status}).`)
}

export const api = new Client()
