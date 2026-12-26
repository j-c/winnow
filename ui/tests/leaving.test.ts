import { beforeEach, describe, expect, it } from 'vitest'
import { createMemoryHistory, createRouter, type Router } from 'vue-router'
import { createDraft, drafts } from '../src/state/drafts'
import { askBeforeLeaving, mayLeave, question } from '../src/state/leaving'

const page = { template: '<p></p>' }
let router: Router

const type = (text = 'typed') => {
    const draft = createDraft({ saved: () => '', send: () => Promise.resolve() })
    draft.value = text
    return draft
}
const go = async (to: string) => {
    const going = router.push(to)
    await new Promise((resolve) => setTimeout(resolve)) // until the guards have run
    return { going }
}

beforeEach(async () => {
    for (const draft of [...drafts]) draft.discard()
    question.value?.(false)
    router = createRouter({
        history: createMemoryHistory(),
        routes: ['/', '/items/:id', '/settings'].map((path) => ({ path, component: page })),
    })
    askBeforeLeaving(router)
    await router.push('/items/a')
})

describe('with text that is not saved', () => {
    it.each(['/', '/items/b', '/settings'])('going to %s asks', async (to) => {
        type()
        await go(to)

        expect(question.value).not.toBeNull()
        expect(router.currentRoute.value.fullPath).toBe('/items/a')
    })

    it('staying changes nothing', async () => {
        const draft = type()
        const { going } = await go('/settings')
        question.value!(false)
        await going

        expect(router.currentRoute.value.fullPath).toBe('/items/a')
        expect(draft.value).toBe('typed')
        expect(draft.state).toBe('unsaved')
        expect(question.value).toBeNull()
    })

    it('leaving gives the text up and goes there', async () => {
        const draft = type()
        const { going } = await go('/settings')
        question.value!(true)
        await going

        expect(router.currentRoute.value.fullPath).toBe('/settings')
        expect(draft.value).toBe('')
        expect(drafts.size).toBe(0)
        expect(question.value).toBeNull()
    })

    it('a jump inside the gist does not ask', async () => {
        const draft = type()
        await router.push('/items/a#t100')

        expect(question.value).toBeNull()
        expect(router.currentRoute.value.hash).toBe('#t100')
        expect(draft.value).toBe('typed')
    })

    it('there is one question at a time, about where one wanted to go last', async () => {
        type()
        const { going: first } = await go('/settings')
        const { going: second } = await go('/items/b')
        question.value!(true)
        await Promise.all([first, second])

        expect(router.currentRoute.value.fullPath).toBe('/items/b')
    })

    it('signing out asks as well', async () => {
        type()
        const answer = mayLeave()
        question.value!(false)

        expect(await answer).toBe(false)
    })
})

describe('without it', () => {
    it('nothing asks', async () => {
        const draft = type()
        draft.value = ''
        await router.push('/settings')

        expect(router.currentRoute.value.fullPath).toBe('/settings')
        expect(await mayLeave()).toBe(true)
    })

    it('saved text does not ask', async () => {
        let saved = ''
        const draft = createDraft({ saved: () => saved, send: async (text: string) => void (saved = text) })
        draft.value = 'words'
        await draft.save()
        await router.push('/settings')

        expect(router.currentRoute.value.fullPath).toBe('/settings')
    })
})
