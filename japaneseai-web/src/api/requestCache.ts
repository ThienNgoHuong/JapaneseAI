import { secureFetch } from './authApi'

type Entry<T> = {
    promise: Promise<T>
    controller: AbortController
    subscribers: number
    expiresAt: number | null
    abortTimer?: ReturnType<typeof setTimeout>
}

export type RequestCache<T> = {
    (key: string, load: (signal: AbortSignal) => Promise<T>, signal?: AbortSignal): Promise<T>
    clear: (prefix?: string) => void
}

function abortReason(signal: AbortSignal) {
    return signal.reason ?? new DOMException('The operation was aborted.', 'AbortError')
}

const registeredCaches = new Set<() => void>()
if (typeof window !== 'undefined') {
    window.addEventListener('auth-expired', () => {
        for (const clear of registeredCaches) clear()
    })
}

// Share pending GETs as well as successful responses. Cancellation belongs to each
// subscriber: unmounting a card must not cancel a request another card still needs.
export function createRequestCache<T>({ ttl = 5 * 60 * 1000, maxEntries = 128, clearOnAuthExpired = true } = {}): RequestCache<T> {
    const entries = new Map<string, Entry<T>>()

    function trim() {
        for (const [key, entry] of entries) {
            if (entries.size <= maxEntries) break
            if (entry.expiresAt !== null) entries.delete(key)
        }
    }

    function clear(prefix?: string) {
        if (!prefix) {
            for (const entry of entries.values()) {
                clearTimeout(entry.abortTimer)
                if (entry.expiresAt === null) entry.controller.abort()
            }
            entries.clear()
            return
        }
        for (const [key, entry] of entries) {
            if (key.startsWith(prefix)) {
                clearTimeout(entry.abortTimer)
                if (entry.expiresAt === null) entry.controller.abort()
                entries.delete(key)
            }
        }
    }

    if (clearOnAuthExpired) registeredCaches.add(() => clear())

    const get = function get(
        key: string,
        load: (signal: AbortSignal) => Promise<T>,
        signal?: AbortSignal,
    ): Promise<T> {
        if (signal?.aborted) return Promise.reject(abortReason(signal))

        let entry = entries.get(key)
        if (entry && (entry.controller.signal.aborted ||
            (entry.expiresAt !== null && entry.expiresAt <= Date.now()))) {
            entries.delete(key)
            entry = undefined
        }

        if (!entry) {
            const controller = new AbortController()
            const created: Entry<T> = {
                controller, subscribers: 0, expiresAt: null,
                promise: Promise.resolve().then(() => load(controller.signal)),
            }
            created.promise = created.promise.then(data => {
                if (controller.signal.aborted) throw abortReason(controller.signal)
                if (ttl > 0) {
                    created.expiresAt = Date.now() + ttl
                    trim()
                } else if (entries.get(key) === created) {
                    entries.delete(key)
                }
                return data
            }).catch(error => {
                if (entries.get(key) === created) entries.delete(key)
                throw error
            })
            entries.set(key, created)
            entry = created
        }

        const current = entry
        // Touch for LRU eviction. Pending entries remain until settled/cancelled.
        entries.delete(key)
        entries.set(key, current)
        clearTimeout(current.abortTimer)
        current.subscribers++

        return new Promise<T>((resolve, reject) => {
            let released = false

            const release = () => {
                if (released) return
                released = true
                signal?.removeEventListener('abort', onAbort)
                current.subscribers--
                if (current.subscribers === 0 && current.expiresAt === null) {
                    // React's StrictMode cleanup/setup immediately resubscribes.
                    // Give it one task to reclaim this GET before aborting it.
                    current.abortTimer = setTimeout(() => {
                        if (current.subscribers === 0 && current.expiresAt === null) {
                            if (entries.get(key) === current) entries.delete(key)
                            current.controller.abort()
                        }
                    }, 0)
                }
            }

            const onAbort = () => {
                release()
                reject(abortReason(signal!))
            }

            signal?.addEventListener('abort', onAbort, { once: true })
            current.promise.then(data => {
                release()
                if (signal?.aborted) reject(abortReason(signal))
                else resolve(data)
            }, error => {
                release()
                reject(error)
            })
        })
    } as RequestCache<T>

    get.clear = clear
    return get
}

const jsonRequests = createRequestCache<unknown>()

export function clearJsonRequestCache(prefix?: string) {
    jsonRequests.clear(prefix)
}

export function getCachedJson<T>(
    url: string,
    errorMessage: string,
    signal?: AbortSignal,
    notFoundMessage?: string,
): Promise<T> {
    return jsonRequests(url, async requestSignal => {
        const response = await secureFetch(url, { signal: requestSignal })
        if (!response.ok) {
            throw new Error(response.status === 404 && notFoundMessage
                ? notFoundMessage : errorMessage)
        }
        return response.json()
    }, signal) as Promise<T>
}
