import { ref } from 'vue'
import type { ItemSummary, Ready, RunningCheck } from './types'

export type Handlers = {
    /** The stream is there: everything on the screen has to be read again, because nothing was sent for what happened before. */
    ready: (about: Ready) => void
    item: (item: ItemSummary) => void
    deleted: (id: string) => void
    check: (running: RunningCheck | null) => void
}

export type Browser = {
    open: (url: string) => EventSource
    page: Pick<Document, 'visibilityState' | 'addEventListener' | 'removeEventListener'>
    /** Tells when the owner comes back from another window. This page may have been visible all the time then. */
    window: Pick<EventTarget, 'addEventListener' | 'removeEventListener'>
    /** False only when Winnow itself said so. */
    hasSession: () => Promise<boolean>
}

const retryAfter = 1000
const silenceFactor = 2.5
const noticeAfter = 5000

/**
 * The one stream of live changes (research R5 and R6). It is closed while the page is in the background and opened again when it is
 * shown, after an error, and after silence: a connection that was lost can look open.
 */
export class Live {
    readonly state = ref<'connected' | 'lost' | 'signedOut'>('lost')
    /** The connection has been missing for so long that the owner should know. */
    readonly isMissed = ref(false)
    /** Winnow was updated since this page was loaded. */
    readonly isOutdated = ref(false)
    /** A video that has played for more than this counts as watched. Null until Winnow has said it. */
    readonly watchedAfterSeconds = ref<number | null>(null)
    #version: string | null = null
    #source: EventSource | null = null
    #retry: ReturnType<typeof setTimeout> | undefined
    #watchdog: ReturnType<typeof setTimeout> | undefined
    #notice: ReturnType<typeof setTimeout> | undefined
    #heartbeatSeconds = 10

    constructor(
        private readonly handlers: Handlers,
        private readonly browser: Browser,
    ) {}

    start(): void {
        this.browser.page.addEventListener('visibilitychange', this.#turned)
        this.browser.window.addEventListener('focus', this.#turned)
        this.#turned()
    }

    stop(): void {
        this.browser.page.removeEventListener('visibilitychange', this.#turned)
        this.browser.window.removeEventListener('focus', this.#turned)
        this.#close()
        this.#missNothing()
    }

    /** Another call found out that there is no session any more. */
    signedOut(): void {
        this.#close()
        this.#missNothing()
        this.state.value = 'signedOut'
    }

    readonly #turned = (): void => {
        if (this.browser.page.visibilityState === 'hidden') {
            this.#close()
            this.#missNothing()
        } else if (this.#source === null) {
            this.#open()
        }
    }

    #missNothing(): void {
        clearTimeout(this.#notice)
        this.#notice = undefined
        this.isMissed.value = false
    }

    #close(): void {
        clearTimeout(this.#retry)
        clearTimeout(this.#watchdog)
        this.#source?.close()
        this.#source = null
        if (this.state.value === 'connected') this.state.value = 'lost'
    }

    #open(): void {
        this.#close()
        if (this.state.value === 'lost') this.#notice ??= setTimeout(() => (this.isMissed.value = true), noticeAfter)
        const source = this.browser.open('/api/v1/events')
        this.#source = source
        const on = <T>(name: string, tell: (data: T) => void) =>
            source.addEventListener(name, (event) => {
                if (this.#source !== source) return
                this.#watch()
                tell(JSON.parse((event as MessageEvent<string>).data) as T)
            })
        on<Ready>('ready', (about) => {
            this.#heartbeatSeconds = about.heartbeatSeconds
            this.#watch()
            this.#missNothing()
            this.state.value = 'connected'
            this.#version ??= about.interfaceVersion
            this.isOutdated.value = about.interfaceVersion !== this.#version
            this.watchedAfterSeconds.value = about.watchedAfterSeconds
            this.handlers.ready(about)
        })
        on<ItemSummary>('item', (item) => this.handlers.item(item))
        on<{ id: string }>('deleted', ({ id }) => this.handlers.deleted(id))
        on<{ running?: RunningCheck | null }>('check', ({ running }) => this.handlers.check(running ?? null))
        on('alive', () => {})
        source.onerror = () => {
            if (this.#source === source) this.#lost()
        }
        this.#watch()
    }

    #watch(): void {
        clearTimeout(this.#watchdog)
        this.#watchdog = setTimeout(() => this.#open(), this.#heartbeatSeconds * silenceFactor * 1000)
    }

    #lost(): void {
        this.#close()
        const retry = setTimeout(() => this.#open(), retryAfter)
        this.#retry = retry
        // An error does not say why. Without a session it makes no sense to try again.
        void this.browser.hasSession().then((there) => {
            if (!there) this.signedOut()
        })
    }
}
