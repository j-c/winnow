import { reactive, ref, shallowRef } from 'vue'

/** Something that the owner starts: only once at a time, and with the reason when it failed. */
export function useTask<Arguments extends unknown[]>(work: (...values: Arguments) => Promise<unknown>) {
    const busy = ref(false)
    const problem = shallowRef<Error | null>(null)

    /** Whether it went through. */
    async function run(...values: Arguments): Promise<boolean> {
        if (busy.value) return false
        busy.value = true
        problem.value = null
        try {
            await work(...values)
            return true
        } catch (reason) {
            problem.value = reason as Error
            return false
        } finally {
            busy.value = false
        }
    }

    return reactive({ busy, problem, run })
}
