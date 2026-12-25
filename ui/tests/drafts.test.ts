import { beforeEach, describe, expect, it } from 'vitest'
import { ref } from 'vue'
import { createDraft, discardDraftsOf, drafts, type Draft } from '../src/state/drafts'

/** What the server has, and what was sent to it. Each save waits until the test answers. */
let saved = ref('')
let sent: { value: string; answer: () => void; refuse: (why: string) => void }[]
let draft: Draft<string>

const turn = () => new Promise((resolve) => setTimeout(resolve))

beforeEach(() => {
    drafts.clear()
    saved = ref('old words')
    sent = []
    draft = createDraft({
        saved: () => saved.value,
        send: (value) =>
            new Promise<void>((resolve, reject) =>
                sent.push({
                    value,
                    answer: () => ((saved.value = value), resolve()),
                    refuse: (why) => reject(new Error(why)),
                }),
            ),
    })
})

describe('a draft', () => {
    it('is none at first, and shows what is saved', () => {
        expect(draft.value).toBe('old words')
        expect(draft.state).toBe('none')
        expect(drafts.size).toBe(0)
    })

    it('starts with typing and ends when what is saved is typed again', () => {
        draft.value = 'new'
        expect([draft.value, draft.state, drafts.size]).toEqual(['new', 'unsaved', 1])

        draft.value = 'old words'
        expect([draft.state, drafts.size]).toEqual(['none', 0])
        expect(sent).toEqual([])
    })

    it('is not touched by an update from the server, which changes what is saved', () => {
        draft.value = 'new'

        saved.value = 'from elsewhere'

        expect([draft.value, draft.state]).toEqual(['new', 'unsaved'])
        draft.discard()
        expect(draft.value).toBe('from elsewhere')
    })

    it('ends when it is saved, and says so until something is typed', async () => {
        draft.value = 'new'
        const saving = draft.save()
        expect(draft.state).toBe('saving')
        expect(drafts.size).toBe(1) // it can still fail
        sent[0]!.answer()
        await saving

        expect([sent[0]!.value, draft.value, draft.state, drafts.size]).toEqual(['new', 'new', 'saved', 0])
        draft.value = 'newer'
        expect(draft.state).toBe('unsaved')
    })

    it('goes on when more was typed while it was saved', async () => {
        draft.value = 'new'
        const saving = draft.save()
        draft.value = 'new and more'
        expect(draft.state).toBe('saving')
        sent[0]!.answer()
        await saving

        expect([draft.value, draft.state, drafts.size]).toEqual(['new and more', 'unsaved', 1])
    })

    it('stays when it could not be saved, with the reason, and can be saved again', async () => {
        draft.value = 'new'
        const saving = draft.save()
        sent[0]!.refuse('Winnow cannot be reached.')
        await saving
        expect([draft.value, draft.state, draft.problem]).toEqual(['new', 'failed', 'Winnow cannot be reached.'])
        expect(drafts.size).toBe(1)

        const again = draft.save()
        expect([draft.state, draft.problem]).toEqual(['saving', null])
        sent[1]!.answer()
        await again
        expect(draft.state).toBe('saved')
    })

    it('is sent once, however often Save is pressed', async () => {
        draft.value = 'new'
        const both = [draft.save(), draft.save()]
        expect(sent).toHaveLength(1)
        sent[0]!.answer()
        await Promise.all(both)

        await draft.save() // nothing to save
        expect(sent).toHaveLength(1)
    })

    it('can be given up, also while it is saved', async () => {
        draft.value = 'new'
        void draft.save()

        draft.discard()
        expect([draft.value, draft.state, drafts.size]).toEqual(['old words', 'none', 0])
        sent[0]!.refuse('too late')
        await turn()
        expect([draft.state, drafts.size]).toEqual(['none', 0])
    })
})

it('a draft of several fields compares them as the owner sees them', () => {
    const correction = createDraft({
        saved: () => ({ verdict: 'skip', words: '' }),
        send: () => Promise.resolve(),
        same: (a, b) => a.verdict === b.verdict && a.words === b.words,
    })

    correction.value = { ...correction.value, words: 'why' }
    expect(correction.state).toBe('unsaved')
    correction.value = { verdict: 'skip', words: '' }
    expect(correction.state).toBe('none')
})

it('the drafts of a deleted gist end, and no others', () => {
    const [one, other] = ['1', '2'].map((of) => createDraft({ of, saved: () => '', send: () => Promise.resolve() }))
    one!.value = 'words'
    other!.value = 'words'

    discardDraftsOf('1')

    expect([one!.state, other!.state, drafts.size]).toEqual(['none', 'unsaved', 1])
})
