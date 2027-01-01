import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { followPresses, isPressed } from '../src/layout/press'

const page = new EventTarget()
const happens = (name: string, button = 0) => page.dispatchEvent(Object.assign(new Event(name), { button }))

vi.stubGlobal('document', page)
followPresses()

beforeEach(() => void vi.useFakeTimers())
afterEach(() => {
    happens('click')
    vi.useRealTimers()
})

it('lasts until the click, which comes after the finger is gone', () => {
    happens('pointerdown')
    vi.advanceTimersByTime(10_000)
    expect(isPressed.value).toBe(true)
    happens('pointerup')
    vi.advanceTimersByTime(100)
    expect(isPressed.value).toBe(true)
    happens('click')
    expect(isPressed.value).toBe(false)
})

it.each(['pointerup', 'pointercancel', 'contextmenu'])('ends soon after %s, when no click comes', (end) => {
    happens('pointerdown')
    happens(end)
    expect(isPressed.value).toBe(true)
    vi.advanceTimersByTime(300)
    expect(isPressed.value).toBe(false)
})

it('goes on when the next one begins right after one without a click', () => {
    happens('pointerdown')
    happens('pointerup')
    vi.advanceTimersByTime(200)
    happens('pointerdown')
    vi.advanceTimersByTime(200)
    expect(isPressed.value).toBe(true)
})

it('is not the other button of a mouse, which opens a menu', () => {
    happens('pointerdown', 2)
    expect(isPressed.value).toBe(false)
})
