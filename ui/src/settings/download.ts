import { api } from '../api/client'

/** Saves a file of Winnow. Without a session the browser would save the refusal as a file, so Winnow is asked about that first. */
export async function download(address: string): Promise<void> {
    await api.checkSession()
    const link = document.createElement('a')
    link.href = address
    link.download = ''
    link.click()
}
