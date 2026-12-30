import { describe, expect, it } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { arrivalIn, link, message, takeArrival } from '../src/library/arrived'

const page = { template: '<p></p>' }
const open = async (address: string) => {
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', component: page }] })
    await router.push(address)
    return router
}
const read = async (address: string) => arrivalIn((await open(address)).currentRoute.value.query)

const video = 'https://www.youtube.com/watch?v=aqz-KE-bpKQ'

describe('what the address of the library says', () => {
    it('a video was added', async () => {
        expect(await read('/?added=01JGK')).toEqual({
            text: '',
            message: { words: 'Added. Its gist is being made.', kind: 'done' },
        })
    })

    it('somebody sent a link', async () => {
        expect(await read(`/?ask=${encodeURIComponent(video)}`)).toEqual({
            text: video,
            message: {
                words: 'Winnow does not know who sent this link. Press “Get gist” to add it.',
                kind: 'question',
            },
        })
    })

    it('there was no video in it', async () => {
        expect(await read('/?novideo=only%20words')).toEqual({
            text: 'only words',
            message: { words: 'There is no YouTube video in this.', kind: 'problem' },
        })
    })

    it.each(['/?novideo=', '/?novideo', '/?novideo=%20'])('nothing came with it: %s', async (address) => {
        expect(await read(address)).toEqual({
            text: '',
            message: { words: 'Nothing arrived. Share the video again.', kind: 'problem' },
        })
    })

    it.each(['/', '/?other=1', '/?ask=', '/?ask', '/?added='])('nothing: %s', async (address) => {
        expect(await read(address)).toBeNull()
    })

    it('two at once: a question is never taken for something that was done', async () => {
        const both = await read(`/?added=01JGK&ask=${encodeURIComponent(video)}&novideo=x`)
        expect(both?.message.kind).toBe('question')
    })

    it('the same word twice: the first counts', async () => {
        expect((await read('/?novideo=one&novideo=two'))?.text).toBe('one')
    })

    it('a long text is cut', async () => {
        expect((await read(`/?novideo=${'a'.repeat(3000)}`))?.text).toBe('a'.repeat(500))
        expect((await read(`/?ask=${'a'.repeat(3000)}`))?.text).toBe('a'.repeat(500))
    })
})

describe('when the page has opened', () => {
    it('the field and the message are filled, and the address is that of the library again', async () => {
        const router = await open(`/?ask=${encodeURIComponent(video)}&other=1#place`)

        await takeArrival(router)

        expect(link.value).toBe(video)
        expect(message.value?.kind).toBe('question')
        expect(router.currentRoute.value.fullPath).toBe('/?other=1#place')
    })

    it('the message goes when the link is changed', async () => {
        await takeArrival(await open('/?novideo=words'))
        expect(message.value).not.toBeNull()

        link.value = 'words and more'

        expect(message.value).toBeNull()
    })

    it('without a word in the address nothing changes', async () => {
        link.value = 'typed'
        const router = await open('/?other=1')

        await takeArrival(router)

        expect(link.value).toBe('typed')
        expect(message.value).toBeNull()
        expect(router.currentRoute.value.fullPath).toBe('/?other=1')
    })
})
