import { afterEach, describe, expect, it, vi } from 'vitest'
import { createRequestCache } from '../src/api/requestCache'

function deferred<T>() {
    let resolve!: (value: T) => void
    const promise = new Promise<T>(done => { resolve = done })
    return { promise, resolve }
}

afterEach(() => { vi.useRealTimers() })

describe('Shared GET requests', () => {
    it('shares an in-flight request and reuses its successful result', async () => {
        const get = createRequestCache<string>()
        const pending = deferred<string>()
        const load = vi.fn<(signal: AbortSignal) => Promise<string>>(() => pending.promise)
        const first = get('school', load)
        const second = get('school', load)
        await Promise.resolve()
        expect(load).toHaveBeenCalledTimes(1)
        pending.resolve('学校')
        await expect(first).resolves.toBe('学校')
        await expect(second).resolves.toBe('学校')
        await expect(get('school', load)).resolves.toBe('学校')
        expect(load).toHaveBeenCalledTimes(1)
    })

    it('cancels one caller without aborting another caller of the same URL', async () => {
        const get = createRequestCache<string>()
        const pending = deferred<string>()
        const load = vi.fn<(signal: AbortSignal) => Promise<string>>(() => pending.promise)
        const controller = new AbortController()
        const cancelled = get('school', load, controller.signal)
        const rejected = expect(cancelled).rejects.toMatchObject({ name: 'AbortError' })
        const live = get('school', load)
        await Promise.resolve()
        controller.abort()
        await rejected
        expect(load.mock.calls[0][0].aborted).toBe(false)
        pending.resolve('学校')
        await expect(live).resolves.toBe('学校')
        expect(load).toHaveBeenCalledTimes(1)
    })

    it('reuses the pending request across StrictMode cleanup/setup', async () => {
        vi.useFakeTimers()
        const get = createRequestCache<string>()
        const pending = deferred<string>()
        const load = vi.fn<(signal: AbortSignal) => Promise<string>>(() => pending.promise)
        const controller = new AbortController()
        const cancelled = get('school', load, controller.signal)
        const rejected = expect(cancelled).rejects.toMatchObject({ name: 'AbortError' })
        controller.abort()
        const remounted = get('school', load)
        await rejected
        await vi.advanceTimersByTimeAsync(0)
        expect(load).toHaveBeenCalledTimes(1)
        expect(load.mock.calls[0][0].aborted).toBe(false)
        pending.resolve('学校')
        await expect(remounted).resolves.toBe('学校')
    })

    it('aborts an abandoned request and lets a later caller retry it', async () => {
        vi.useFakeTimers()
        const get = createRequestCache<string>()
        const pending = deferred<string>()
        const load = vi.fn((_signal: AbortSignal) => pending.promise)
        const controller = new AbortController()
        const first = get('school', load, controller.signal)
        const rejected = expect(first).rejects.toMatchObject({ name: 'AbortError' })
        await Promise.resolve()
        controller.abort()
        await rejected
        await vi.advanceTimersByTimeAsync(0)
        expect(load.mock.calls[0][0].aborted).toBe(true)
        const fresh = vi.fn(async () => 'new result')
        await expect(get('school', fresh)).resolves.toBe('new result')
        pending.resolve('stale result')
        await Promise.resolve()
        await expect(get('school', fresh)).resolves.toBe('new result')
        expect(fresh).toHaveBeenCalledTimes(1)
    })

    it('does not start a request for an already aborted caller', async () => {
        const get = createRequestCache<string>()
        const load = vi.fn(async () => '学校')
        const controller = new AbortController()
        controller.abort()
        await expect(get('school', load, controller.signal)).rejects.toMatchObject({ name: 'AbortError' })
        expect(load).not.toHaveBeenCalled()
    })

    it('evicts failures so the next request can recover', async () => {
        const get = createRequestCache<string>()
        const load = vi.fn<(_signal: AbortSignal) => Promise<string>>()
            .mockRejectedValueOnce(new Error('offline')).mockResolvedValue('学校')
        await expect(get('school', load)).rejects.toThrow('offline')
        await expect(get('school', load)).resolves.toBe('学校')
        await expect(get('school', load)).resolves.toBe('学校')
        expect(load).toHaveBeenCalledTimes(2)
    })

    it('expires successful responses and bounds the cache with LRU eviction', async () => {
        vi.useFakeTimers()
        const get = createRequestCache<string>({ ttl: 1000, maxEntries: 2 })
        const load = vi.fn(async () => 'result')
        await get('a', load)
        await get('b', load)
        await get('a', load)
        await get('c', load)
        await get('a', load)
        expect(load).toHaveBeenCalledTimes(3)
        await get('b', load)
        expect(load).toHaveBeenCalledTimes(4)
        await vi.advanceTimersByTimeAsync(1000)
        await get('b', load)
        expect(load).toHaveBeenCalledTimes(5)
    })
})
