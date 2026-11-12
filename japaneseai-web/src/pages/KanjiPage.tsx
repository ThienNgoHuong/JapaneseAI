
import { useEffect, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { searchKanji, type Kanji } from '../api/kanjiApi'

export default function KanjiPage() {
    const [searchParams, setSearchParams] = useSearchParams()
    const initialKeyword = searchParams.get('q') ?? ''

    const inputRef = useRef<HTMLInputElement>(null)
    const timerRef = useRef<ReturnType<typeof setTimeout> | null>(null)
    const requestIdRef = useRef(0)
    const controllerRef = useRef<AbortController | null>(null)

    const [results, setResults] = useState<Kanji[]>([])
    const [loading, setLoading] = useState(false)
    const [error, setError] = useState('')
    const [hasSearched, setHasSearched] = useState(false)

    function scheduleSearch(value: string) {
        if (timerRef.current) {
            clearTimeout(timerRef.current)
        }

        controllerRef.current?.abort()

        const requestId = ++requestIdRef.current
        const keyword = value.trim()

        if (!keyword) {
            setResults([])
            setLoading(false)
            setError('')
            setHasSearched(false)
            setSearchParams({}, { replace: true })
            return
        }

        setLoading(true)
        setError('')
        setHasSearched(false)

        timerRef.current = setTimeout(async () => {
            const controller = new AbortController()
            controllerRef.current = controller

            setSearchParams({ q: keyword }, { replace: true })

            try {
                const data = await searchKanji(keyword, controller.signal)

                if (
                    !controller.signal.aborted &&
                    requestId === requestIdRef.current
                ) {
                    setResults(data)
                }
            } catch (err) {
                if (
                    !controller.signal.aborted &&
                    requestId === requestIdRef.current
                ) {
                    console.error(err)
                    setError('Không thể tìm kiếm Kanji.')
                }
            } finally {
                if (
                    !controller.signal.aborted &&
                    requestId === requestIdRef.current
                ) {
                    setLoading(false)
                    setHasSearched(true)
                }
            }
        }, 600)
    }

    useEffect(() => {
        if (initialKeyword) {
            scheduleSearch(initialKeyword)
        }

        return () => {
            if (timerRef.current) {
                clearTimeout(timerRef.current)
            }

            controllerRef.current?.abort()
            requestIdRef.current++
        }

        // Chỉ chạy khi component được mount.
        // eslint-disable-next-line react-hooks/exhaustive-deps
    }, [])

    return (
        <main className="container">
            <header>
                <h1>漢字 Kanji Dictionary</h1>
                <p>Tra cứu chữ Hán trong tiếng Nhật</p>
            </header>

            <form
                className="search-form"
                onSubmit={(e) => {
                    e.preventDefault()
                    scheduleSearch(inputRef.current?.value ?? '')
                }}
            >
                <input
                    ref={inputRef}
                    type="text"
                    lang="ja"
                    autoComplete="off"
                    spellCheck={false}
                    placeholder="Nhập Kanji, ví dụ: 学, 日, 水..."
                    defaultValue={initialKeyword}
                    maxLength={100}
                    onInput={(e) => {
                        scheduleSearch(e.currentTarget.value)
                    }}
                    onCompositionEnd={(e) => {
                        scheduleSearch(e.currentTarget.value)
                    }}
                />

                <button type="submit">
                    Tra Kanji
                </button>
            </form>

            {loading && <p>Đang tìm kiếm...</p>}

            {error && <p className="error">{error}</p>}

            {!loading &&
                hasSearched &&
                results.length === 0 &&
                !error && (
                    <p>Không tìm thấy Kanji phù hợp.</p>
                )}

            <section className="results">
                {results.map((kanji) => (
                    <Link
                        key={kanji.literal}
                        to={`/kanji/${encodeURIComponent(kanji.literal)}`}
                        state={{ search: inputRef.current?.value.trim() ?? '' }}
                        className="vocabulary-link"
                    >
                        <article className="vocabulary-card">
                            <h2 className="kanji-character">
                                {kanji.literal}
                            </h2>

                            <p>
                                <strong>Âm Hán Việt:</strong>{' '}
                                {kanji.sinoVietnameseReadings.join(', ') || '—'}
                            </p>

                            <p>
                                <strong>Số nét:</strong> {kanji.strokeCount || '—'}
                            </p>

                            <p>
                                <strong>On:</strong>{' '}
                                {kanji.onReadings.join('、') || '—'}
                            </p>

                            <p>
                                <strong>Kun:</strong>{' '}
                                {kanji.kunReadings.join('、') || '—'}
                            </p>

                            {kanji.vietnameseMeanings.length > 0 && (
                                <p>
                                    <strong>VI:</strong>{' '}
                                    {kanji.vietnameseMeanings.join('; ')}
                                </p>
                            )}

                            <p>
                                <strong>EN:</strong>{' '}
                                {kanji.englishMeanings.join('; ') || '—'}
                            </p>
                        </article>
                    </Link>
                ))}
            </section>
        </main>
    )
}
