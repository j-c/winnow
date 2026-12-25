import { type MaybeRefOrGetter, toValue, watchPostEffect } from 'vue'
import { headingIsThere } from './layout/announce'

/** Names the gist or page in the tab's title, as soon as its name is known. Winnow's name alone is the library. */
export const useTitle = (name: MaybeRefOrGetter<string | null | undefined>) =>
    watchPostEffect(() => {
        const text = toValue(name)
        if (text === undefined) return
        document.title = text === null ? 'Winnow' : `${text} · Winnow`
        headingIsThere()
    })
