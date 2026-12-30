import { useCallback, useEffect, useState } from 'react'
import { learningRequest } from '../api/learningApi'
import { createRequestCache } from '../api/requestCache'

// Deduplicates simultaneous and StrictMode-remounted GETs (0ms TTL keeps every
// explicit navigation/reload fresh and prevents stale state across test runs).
const learningInFlight = createRequestCache<unknown>({ ttl: 0, maxEntries: 64 })

export function useLearning<T>(path: string, event?: string | string[]) {
  const [revision, setRevision] = useState(0)
  const key = path + ':' + revision
  const [result, setResult] = useState<{ key: string; data?: T; error?: string }>({ key: '' })

  useEffect(() => {
    if (!path) return
    const ctrl = new AbortController()
    const requestKey = `${path}:${revision}`
    void learningInFlight(
      requestKey,
      signal => learningRequest<T>(path, 'GET', undefined, signal),
      ctrl.signal,
    ).then(data => {
      if (!ctrl.signal.aborted) setResult({ key, data: data as T })
    }).catch(e => {
      if (!ctrl.signal.aborted) setResult(prev => ({ key, data: prev.data, error: e instanceof Error ? e.message : String(e) }))
    })
    return () => ctrl.abort()
  }, [path, key, revision])

  const eventKey = Array.isArray(event) ? event.join(',') : (event ?? '')
  useEffect(() => {
    if (!eventKey) return
    const events = eventKey.split(',').filter(Boolean)
    const change = () => setRevision(x => x + 1)
    for (const name of events) window.addEventListener(name, change)
    return () => { for (const name of events) window.removeEventListener(name, change) }
  }, [eventKey])

  const reload = useCallback(() => setRevision(x => x + 1), [])
  const update = useCallback((data: T) => setResult({ key, data }), [key])
  const pending = Boolean(path) && key !== result.key
  const hasData = result.data !== undefined

  return {
    update,
    data: result.data,
    error: pending ? undefined : result.error,
    loading: pending && !hasData,
    refreshing: pending && hasData,
    reload,
  }
}
