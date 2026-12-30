import { describe, expect, it } from 'vitest'
import home from '../extension/home.json'
import manifest from '../extension/manifest.json'
import tokens from '../public/css/tokens.css?raw'

const texts = import.meta.glob<string>('../extension/*.{html,js,css}', {
    query: '?raw',
    import: 'default',
    eager: true,
})
const pictures = import.meta.glob<string>('../extension/*.png', { query: '?inline', import: 'default', eager: true })
const nameOf = (path: string) => path.split('/').at(-1)!
const files = Object.keys(import.meta.glob('../extension/*')).map(nameOf)
const read = (file: string) => texts[`../extension/${file}`]!

describe('what the button asks the browser for (contracts/browser-button.md)', () => {
    it('is three permissions, and no host before the owner names one', () => {
        expect(manifest.permissions).toEqual(['activeTab', 'contextMenus', 'storage'])
        expect(manifest.optional_host_permissions).toEqual(['https://*/*', 'http://*/*'])
        expect(manifest).not.toHaveProperty('host_permissions')
        expect(manifest).not.toHaveProperty('optional_permissions')
    })
    it('is nothing in the pages of others, and nothing that they can call', () => {
        for (const key of ['content_scripts', 'externally_connectable', 'web_accessible_resources']) {
            expect(manifest).not.toHaveProperty(key)
        }
    })
    it('is a browser in which the small window can be opened by itself', () => {
        expect(manifest.manifest_version).toBe(3)
        expect(manifest.minimum_chrome_version).toBe('127')
    })
    it('keeps its identity when it is loaded from another folder', () => expect(manifest.key).toMatch(/^MII[\w+/]+=*$/))
})

describe('its files', () => {
    it('are all there, and none is left over', () => {
        const named = [
            'manifest.json',
            manifest.action.default_popup,
            manifest.options_page,
            manifest.background.service_worker,
            ...Object.values(manifest.icons),
            ...Object.values(manifest.action.default_icon),
        ]
        const used = files
            .filter((f) => /\.(html|js)$/.test(f))
            .flatMap((f) => [...read(f).matchAll(/(?:src|href)="([\w.-]+)"|from '\.\/([\w.-]+)'/g)])
        expect([...new Set([...named, ...used.map((m) => m[1] ?? m[2]!)])].sort()).toEqual([...files].sort())
    })
    it.each(Object.entries(manifest.icons))('has a picture of %s pixels', (size, file) => {
        // A PNG has its width and height as two numbers of four bytes, from byte 16 on.
        const start = atob(pictures[`../extension/${file}`]!.split(',')[1]!.slice(0, 32))
        const number = (at: number) => [0, 1, 2, 3].reduce((sum, i) => sum * 256 + start.charCodeAt(at + i), 0)
        expect([number(16), number(20)]).toEqual([Number(size), Number(size)])
    })
    it('name no server, and make no text into a part of a page', () => {
        for (const file of files.filter((f) => /\.(html|js|css)$/.test(f))) {
            const others = [...read(file).matchAll(/https?:\/\/([\w.-]+\w)/g)].map((m) => m[1])
            expect(others.filter((host) => !['www.youtube.com', 'winnow.example.com'].includes(host!))).toEqual([])
            expect(read(file)).not.toMatch(/innerHTML|outerHTML|insertAdjacentHTML|document\.write|eval\(/)
        }
    })
    it('have no address of a Winnow, before one is downloaded from there', () =>
        expect(home).toEqual({ address: null }))
    it('have the colours of Winnow', () => {
        const colours = (css: string) =>
            new Map([...css.matchAll(/(--wn-[\w-]+):\s*([^;]+);/g)].map((m) => [m[1]!, m[2]!.replace(/\s+/g, '')]))
        const winnow = colours(tokens)
        const own = colours(read('style.css'))
        expect(own.size).toBeGreaterThan(5)
        for (const [name, value] of own) expect([name, value]).toEqual([name, winnow.get(name)])
    })
})
