import { beforeEach, describe, expect, it, vi } from 'vitest'

/** As Chromium sends it. */
class Offered extends Event {
    prompt = vi.fn(() => Promise.resolve())
    userChoice: Promise<{ outcome: string }>
    constructor(outcome = 'accepted') {
        super('beforeinstallprompt', { cancelable: true })
        this.userChoice = Promise.resolve({ outcome })
    }
}

describe('the offer of the browser to install Winnow', () => {
    let page: EventTarget
    let state: typeof import('../src/state/installing')
    const description = { remove: vi.fn() }

    async function openOn(userAgent: string) {
        page = new EventTarget()
        description.remove.mockClear()
        vi.unstubAllGlobals()
        vi.stubGlobal('addEventListener', page.addEventListener.bind(page))
        vi.stubGlobal('navigator', { userAgent })
        vi.resetModules()
        state = await import('../src/state/installing')
        vi.stubGlobal('document', {
            querySelector: (what: string) => (what === 'link[rel=manifest]' ? description : null),
        })
        state.holdBackOffer()
    }
    beforeEach(() => openOn('Mozilla/5.0 (Linux; Android 10; K) Chrome/143 Mobile Safari/537.36'))

    it('is only there on Android, where the page keeps its description as an app', async () => {
        expect(state.isAndroid).toBe(true)
        expect(description.remove).not.toHaveBeenCalled()

        await openOn('Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/143 Safari/537.36 Edg/143')

        expect(state.isAndroid).toBe(false)
        expect(description.remove).toHaveBeenCalledOnce()
    })

    it('is held back and kept', () => {
        const offered = new Offered()

        page.dispatchEvent(offered)

        expect(offered.defaultPrevented).toBe(true)
        expect(offered.prompt).not.toHaveBeenCalled()
        expect(state.offer.value).toBe(offered)
    })

    it.each(['accepted', 'dismissed'])('is made once, and %s', async (outcome) => {
        const offered = new Offered(outcome)
        page.dispatchEvent(offered)

        await state.install()
        await state.install()

        expect(offered.prompt).toHaveBeenCalledOnce()
        expect(state.offer.value).toBeNull()
        expect(state.answer.value).toBe(outcome)
    })

    it('stays until it is answered', async () => {
        const offered = new Offered()
        let decide = (_: { outcome: string }) => {}
        offered.userChoice = new Promise((done) => (decide = done))
        page.dispatchEvent(offered)

        const installing = state.install()

        expect(state.offer.value).toBe(offered)
        decide({ outcome: 'accepted' })
        await installing
        expect(state.offer.value).toBeNull()
    })

    it('is not lost when it comes again before the answer was taken', async () => {
        const again = new Offered()
        const offered = new Offered('dismissed')
        offered.prompt.mockImplementation(async () => void page.dispatchEvent(again))
        page.dispatchEvent(offered)

        await state.install()

        expect(state.offer.value).toBe(again)
        expect(state.answer.value).toBeNull()
    })

    it('can come again, and then the last answer says nothing any more', async () => {
        page.dispatchEvent(new Offered('dismissed'))
        await state.install()

        page.dispatchEvent(new Offered())

        expect(state.offer.value).not.toBeNull()
        expect(state.answer.value).toBeNull()
    })

    it('counts as declined when the browser does not ask', async () => {
        const offered = new Offered()
        offered.prompt.mockRejectedValue(new Error('No press.'))
        page.dispatchEvent(offered)

        await state.install()

        expect(state.answer.value).toBe('dismissed')
    })

    it('is gone when Winnow was installed in another way', () => {
        page.dispatchEvent(new Offered())

        page.dispatchEvent(new Event('appinstalled'))

        expect(state.offer.value).toBeNull()
    })
})
