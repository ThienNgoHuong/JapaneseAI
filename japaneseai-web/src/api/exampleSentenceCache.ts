
import {
    searchExampleSentences,
    type ExampleSentence,
} from './exampleSentenceApi'

type CacheEntry = {
    promise: Promise<ExampleSentence[]>
    createdAt: number
}

const cache = new Map<string, CacheEntry>()

const CACHE_TTL = 5 * 60 * 1000

function getCacheKey(keyword: string, limit: number) {
    return `${keyword.trim()}:${limit}`
}

export function prefetchExampleSentences(
    keyword: string,
    limit = 5,
): Promise<ExampleSentence[]> {
    const query = keyword.trim()

    if (!query) {
        return Promise.resolve([])
    }

    const key = getCacheKey(query, limit)
    const existing = cache.get(key)

    if (
        existing &&
        Date.now() - existing.createdAt < CACHE_TTL
    ) {
        return existing.promise
    }

    const promise = searchExampleSentences(query, limit)
        .catch(error => {
            cache.delete(key)
            throw error
        })

    cache.set(key, {
        promise,
        createdAt: Date.now(),
    })

    return promise
}
