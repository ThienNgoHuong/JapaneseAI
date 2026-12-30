import PageFeedback from './PageFeedback'
import LoadingSpinner from './LoadingSpinner'
import { translate as t, useUiLanguage } from '../i18n/language'
import { useMeaningLanguage } from './MeaningLanguage'
import { useCallback, useEffect, useRef, useState } from 'react'
import { Outlet, useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import DictionarySearch, { type SearchSuggestion } from './DictionarySearch'
import { searchVocabulary, type Vocabulary } from '../api/vocabularyApi'
import { searchKanji, type Kanji } from '../api/kanjiApi'
import { prefetchExampleSentences } from '../api/exampleSentenceCache'

type SearchMode = 'vocabulary' | 'kanji'
type SearchResults = Vocabulary[] | Kanji[]

export type DictionaryContext = {
    submitSearch: (value: string) => void
}

function searchUrl(mode: SearchMode, query: string, id?: string | number) {
    const base = mode === 'kanji' ? '/kanji' : '/dictionary'
    const path = id === undefined ? base : `${base}/${encodeURIComponent(String(id))}`
    const params = new URLSearchParams()
    if (query.trim()) params.set('q', query.trim())
    return params.size ? `${path}?${params}` : path
}

function startExamplePrefetch(value: string) {
    void prefetchExampleSentences(value, 5).catch(err => {
        console.warn(t('Không thể prefetch câu ví dụ:'), err)
    })
}

export default function DictionaryLayout() {
  useUiLanguage();

    const meanings = useMeaningLanguage()
    const navigate = useNavigate()
    const location = useLocation()
    const [searchParams] = useSearchParams()
    const mode: SearchMode = location.pathname.startsWith('/kanji') ? 'kanji' : 'vocabulary'
    // An absent or empty q means an empty search, including after Back/Forward.
    const urlKeyword = searchParams.get('q') ?? ''
    const isTabRoot = location.pathname === '/dictionary' || location.pathname === '/kanji'

    const [keyword, setKeyword] = useState(urlKeyword)
    const [results, setResults] = useState<Vocabulary[]>([])
    const [kanjiResults, setKanjiResults] = useState<Kanji[]>([])
    const [loading, setLoading] = useState(false)
    const [submitting, setSubmitting] = useState(false)
    const [error, setError] = useState('')
    const keywordRef = useRef(urlKeyword)
    const timerRef = useRef<ReturnType<typeof setTimeout> | null>(null)
    const controllerRef = useRef<AbortController | null>(null)
    const requestIdRef = useRef(0)
    const navigateRef = useRef(navigate)
    const cacheRef = useRef({
        vocabulary: new Map<string, Vocabulary[]>(),
        kanji: new Map<string, Kanji[]>(),
    })

    useEffect(() => { navigateRef.current = navigate }, [navigate])

    const cancelCurrentSearch = useCallback(() => {
        if (timerRef.current) clearTimeout(timerRef.current)
        timerRef.current = null
        controllerRef.current?.abort()
        controllerRef.current = null
        ++requestIdRef.current
    }, [])

    const loadResults = useCallback(async (
        query: string, searchMode: SearchMode, signal: AbortSignal,
    ): Promise<SearchResults> => {
        if (searchMode === 'kanji') {
            const cached = cacheRef.current.kanji.get(query)
            if (cached !== undefined) return cached
            const data = await searchKanji(query, signal)
            if (!signal.aborted) cacheRef.current.kanji.set(query, data)
            return data
        }
        const cached = cacheRef.current.vocabulary.get(query)
        if (cached !== undefined) return cached
        const data = await searchVocabulary(query, signal)
        if (!signal.aborted) cacheRef.current.vocabulary.set(query, data)
        return data
    }, [])

    const runSearch = useCallback((
        value: string, searchMode: SearchMode, delay = 600, openFirst = false, replace = true,
    ) => {
        cancelCurrentSearch()
        keywordRef.current = value
        setKeyword(value)
        setResults([])
        setKanjiResults([])
        setError('')
        const query = value.trim()
        if (!query) {
            setLoading(false)
            setSubmitting(false)
            return
        }

        const controller = new AbortController()
        controllerRef.current = controller
        const requestId = requestIdRef.current

        const execute = async () => {
            timerRef.current = null
            setLoading(true)
            if (openFirst) setSubmitting(true)
            try {
                const data = await loadResults(query, searchMode, controller.signal)
                if (controller.signal.aborted || requestId !== requestIdRef.current) return

                if (searchMode === 'kanji') setKanjiResults(data as Kanji[])
                else setResults(data as Vocabulary[])

                if (openFirst && data.length) {
                    const first = data[0]
                    const id = 'literal' in first ? first.literal : first.id
                    startExamplePrefetch('literal' in first ? first.literal : first.word)
                    navigateRef.current(searchUrl(searchMode, query, id), {
                        state: { search: query }, replace,
                    })
                } else if (openFirst) {
                    setError(t('Không tìm thấy kết quả phù hợp.'))
                }
            } catch (err) {
                if (!controller.signal.aborted && requestId === requestIdRef.current) {
                    setError(err instanceof Error ? err.message : t('Không thể tìm kiếm.'))
                }
            } finally {
                if (!controller.signal.aborted && requestId === requestIdRef.current) {
                    setLoading(false)
                    setSubmitting(false)
                    controllerRef.current = null
                }
            }
        }

        const cached = searchMode === 'kanji'
            ? cacheRef.current.kanji.get(query)
            : cacheRef.current.vocabulary.get(query)
        if (delay === 0 || cached !== undefined) void execute()
        else timerRef.current = setTimeout(() => { void execute() }, delay)
    }, [cancelCurrentSearch, loadResults])

    useEffect(() => {
        // Navigations restore the committed URL. Editing only refreshes suggestions.
        // Switching between sibling details leaves this effect and its cache alone.
        runSearch(urlKeyword, mode, 0, isTabRoot)
        return cancelCurrentSearch
    }, [mode, urlKeyword, isTabRoot, runSearch, cancelCurrentSearch])

    useEffect(() => {
        // A sibling detail may keep the same q while discarding an unsubmitted draft.
        // Restore it on navigation without restarting an unchanged search.
        if (keywordRef.current !== urlKeyword) {
            runSearch(urlKeyword, mode, 0, isTabRoot)
        }
    }, [location.key, urlKeyword, mode, isTabRoot, runSearch])

    function updateDraft(value: string) {
        cancelCurrentSearch()
        keywordRef.current = value
        setKeyword(value)
        setResults([])
        setKanjiResults([])
        setLoading(false)
        setSubmitting(false)
        setError('')
    }

    function openSearch(searchMode: SearchMode, value: string) {
        const query = value.trim()
        updateDraft(query)
        const target = searchUrl(searchMode, query)
        const root = searchMode === 'kanji' ? '/kanji' : '/dictionary'
        if (location.pathname === root && urlKeyword === query) {
            runSearch(query, searchMode, 0, true)
        } else {
            navigate(target)
        }
    }

    function submitSearch(value: string) {
        const query = value.trim()
        if (!query) { openSearch(mode, value); return }
        // A submitted query runs immediately, independent of the suggestion debounce
        // or whether the current URL already contains the same query.
        runSearch(query, mode, 0, true, false)
    }

    const suggestions: SearchSuggestion[] = mode === 'kanji'
        ? kanjiResults.map(kanji => ({
            id: kanji.literal, title: kanji.literal,
            subtitle: kanji.sinoVietnameseReadings.join(', '),
        }))
        : results.map(item => ({
            id: String(item.id), title: item.word, subtitle: item.readings.join('、'),
            description: item.senses.flatMap(sense =>
                meanings(sense),
            ).slice(0, 2).join('; '),
        }))

    return (
        <div className="dictionary-layout">
            <div className="dictionary-layout-search">
                <DictionarySearch
                    mode={mode}
                    value={keyword}
                    loading={loading}
                    submitting={submitting}
                    suggestions={suggestions}
                    onDraftChange={updateDraft}
                    onChange={value => runSearch(value, mode)}
                    onSearch={submitSearch}
                    onModeChange={openSearch}
                    onSelectSuggestion={suggestion => {
                        const search = keywordRef.current.trim()
                        cancelCurrentSearch()
                        setLoading(false)
                        setSubmitting(true)
                        if (mode === 'kanji') startExamplePrefetch(suggestion.id)
                        else {
                            const selected = cacheRef.current.vocabulary.get(search)
                                ?.find(item => String(item.id) === suggestion.id)
                            if (selected) startExamplePrefetch(selected.word)
                        }
                        const target = searchUrl(mode, search, suggestion.id)
                        navigate(target, { state: { search } })
                        setTimeout(() => setSubmitting(false), 350)
                    }}
                />
            </div>
            <div className="dictionary-layout-content">
                {submitting && isTabRoot && (
                    <div className="search-status-banner" role="status" aria-live="polite">
                        <LoadingSpinner size="sm" label={t('Đang tra cứu...')} />
                    </div>
                )}
                {error && <PageFeedback title="Không thể tìm kiếm." description={error} onRetry={() => submitSearch(keyword)} />}
                <Outlet context={{ submitSearch } satisfies DictionaryContext} />
            </div>
        </div>
    )
}
