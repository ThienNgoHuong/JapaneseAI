
import { useEffect, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import {
    searchVocabulary,
    type Vocabulary,
} from '../api/vocabularyApi'

export default function DictionaryPage() {
    const [searchParams, setSearchParams] = useSearchParams()

    const initialKeyword = searchParams.get('q') ?? ''

    const inputRef = useRef<HTMLInputElement>(null)
    const timerRef = useRef<ReturnType<typeof setTimeout> | null>(null)
    const requestIdRef = useRef(0)
    const composingRef = useRef(false)

    const [results, setResults] = useState<Vocabulary[]>([])
    const [loading, setLoading] = useState(false)
    const [error, setError] = useState('')
    const [hasSearched, setHasSearched] = useState(false)

    // Tìm kiếm sau khi ngừng nhập
    function scheduleSearch(value: string) {
        if (timerRef.current) {
            clearTimeout(timerRef.current)
        }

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
            setSearchParams(
                { q: keyword },
                { replace: true }
            )

            try {
                console.log('Searching:', keyword)

                const data = await searchVocabulary(keyword)

                if (requestId === requestIdRef.current) {
                    setResults(data)
                }
            } catch (err) {
                if (requestId === requestIdRef.current) {
                    console.error(err)
                    setError('Không thể tìm kiếm từ vựng.')
                }
            } finally {
                if (requestId === requestIdRef.current) {
                    setLoading(false)
                    setHasSearched(true)
                }
            }
        }, 600)
    }

    // Tìm kiếm từ URL khi mở trang lần đầu
    useEffect(() => {
        if (initialKeyword) {
            scheduleSearch(initialKeyword)
        }

        return () => {
            if (timerRef.current) {
                clearTimeout(timerRef.current)
            }
            requestIdRef.current++
        }
        // Chỉ khởi tạo một lần khi trang được mount
        // eslint-disable-next-line react-hooks/exhaustive-deps
    }, [])

    return (
        <main className="container">
            <header>
                <h1>日本語 JapaneseAI</h1>
                <p>Tra cứu từ điển tiếng Nhật</p>
            </header>

            <form
                className="search-form"
                onSubmit={(event) => {
                    event.preventDefault()

                    if (composingRef.current) return

                    scheduleSearch(inputRef.current?.value ?? '')
                }}
            >
                <input
                    ref={inputRef}
                    type="text"
                    lang="ja"
                    autoComplete="off"
                    spellCheck={false}
                    placeholder="Nhập Kanji, Kana, tiếng Anh hoặc tiếng Việt..."
                    defaultValue={initialKeyword}
                    onInput={(event) => {
                        if (!composingRef.current) {
                            scheduleSearch(event.currentTarget.value)
                        }
                    }}
                    onCompositionStart={() => {
                        composingRef.current = true
                    }}
                    onCompositionEnd={(event) => {
                        composingRef.current = false
                        scheduleSearch(event.currentTarget.value)
                    }}
                    maxLength={100}
                />

                <button type="submit" disabled={loading}>
                    {loading ? 'Đang tìm...' : 'Tra từ'}
                </button>
            </form>

            {loading && <p>Đang tìm kiếm...</p>}

            {error && <p className="error">{error}</p>}

            {!loading &&
                hasSearched &&
                results.length === 0 &&
                !error && (
                    <p>Không tìm thấy từ phù hợp.</p>
                )}

            <section className="results">
                {results.map((item) => (
                    <Link
                        key={item.id}
                        to={`/dictionary/${item.id}`}
                        state={{
                            search: inputRef.current?.value.trim() ?? ''
                        }}
                        className="vocabulary-link"
                    >
                        <article className="vocabulary-card">
                            <h2>{item.word}</h2>

                            <p className="reading">
                                {item.readings.join('、') || item.word}
                            </p>

                            {item.jlptLevel && (
                                <span className="jlpt">
                                    JLPT N{item.jlptLevel}
                                </span>
                            )}

                            {item.senses.slice(0, 2).map((sense) => (
                                <div key={sense.order} className="sense">
                                    {sense.vietnameseMeanings.length > 0 && (
                                        <p>
                                            <strong>VI:</strong>{' '}
                                            {sense.vietnameseMeanings.join('; ')}
                                        </p>
                                    )}

                                    {sense.englishMeanings.length > 0 && (
                                        <p>
                                            <strong>EN:</strong>{' '}
                                            {sense.englishMeanings.join('; ')}
                                        </p>
                                    )}
                                </div>
                            ))}
                        </article>
                    </Link>
                ))}
            </section>
        </main>
    )
}
