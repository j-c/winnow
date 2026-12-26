import { computed, reactive, ref, shallowRef, type ShallowRef } from 'vue'

/** The states of data-model.md, "Draft". `saved` is `none` right after saving, to say so. */
export type DraftState = 'none' | 'unsaved' | 'saving' | 'saved' | 'failed'

export type Draft<T> = {
    /** What the field shows: what is typed, or else what is saved. */
    value: T
    readonly state: DraftState
    readonly problem: string | null
    save: () => Promise<void>
    discard: () => void
}

/** All drafts with something that is not saved. They live only here, in memory (FR-025). */
export const drafts = reactive(new Set()) as Set<Draft<unknown>>

/**
 * What is typed in one field and not saved. An update from the server changes `saved` and never the draft.
 * @param options.send Saves the value, so that `saved` has it when the promise is fulfilled.
 */
export function createDraft<T>(options: { saved: () => T; send: (value: T) => Promise<unknown> }): Draft<T> {
    const typed: ShallowRef<{ value: T } | null> = shallowRef(null)
    const sending: ShallowRef<symbol | null> = shallowRef(null)
    const justSaved = ref(false)
    const problem = ref<string | null>(null)

    const isOpen = () => typed.value !== null && !Object.is(typed.value.value, options.saved())
    const register = () => (isOpen() ? drafts.add(self as Draft<unknown>) : drafts.delete(self as Draft<unknown>))

    async function save() {
        if (sending.value !== null || !isOpen()) return
        const mine = Symbol()
        const value = typed.value!.value
        sending.value = mine
        problem.value = null
        let refused: string | null = null
        try {
            await options.send(value)
        } catch (reason) {
            refused = reason instanceof Error ? reason.message : String(reason)
        }
        if (sending.value !== mine) return // given up meanwhile
        sending.value = null
        problem.value = refused
        if (refused === null) {
            justSaved.value = true
            if (typed.value !== null && Object.is(typed.value.value, value)) typed.value = null
        }
        register()
    }

    const self: Draft<T> = reactive({
        value: computed({
            get: () => (typed.value === null ? options.saved() : typed.value.value),
            set: (value: T) => {
                typed.value = { value }
                justSaved.value = false
                if (sending.value === null) problem.value = null
                register()
            },
        }),
        state: computed((): DraftState => {
            if (sending.value !== null) return 'saving'
            if (!isOpen()) return justSaved.value ? 'saved' : 'none'
            return problem.value === null ? 'unsaved' : 'failed'
        }),
        problem,
        save,
        discard: () => {
            typed.value = null
            sending.value = null
            problem.value = null
            justSaved.value = false
            drafts.delete(self as Draft<unknown>)
        },
    }) as Draft<T>
    return self
}
