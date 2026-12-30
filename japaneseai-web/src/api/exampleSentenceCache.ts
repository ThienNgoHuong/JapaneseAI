import { createRequestCache } from './requestCache'
import {
    searchExampleSentences,
    type ExampleSentence,
} from './exampleSentenceApi'

const exampleCache = createRequestCache<ExampleSentence[]>({ ttl: 5 * 60 * 1000, maxEntries: 128 })

function getCacheKey(keyword: string, limit: number) {
    return `${keyword.trim()}:${limit}`
}

export function prefetchExampleSentences(
    keyword: string,
    limit = 5,
    signal?: AbortSignal,
): Promise<ExampleSentence[]> {
    const query = keyword.trim()

    if (!query) {
        return Promise.resolve([])
    }

    return exampleCache(
        getCacheKey(query, limit),
        requestSignal => searchExampleSentences(query, limit, requestSignal),
        signal,
    )
}
