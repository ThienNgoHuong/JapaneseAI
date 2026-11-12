import { useEffect, useState } from 'react'
import { Link, useLocation, useParams } from 'react-router-dom'
import {
    getVocabularyById,
    type Vocabulary,
} from '../api/vocabularyApi'
import ExampleSentences from '../components/ExampleSentences'

type DictionaryLocationState = {
    search?: string
}

export default function VocabularyDetailPage() {
    const { id } = useParams()
    const location = useLocation()

    const state = location.state as DictionaryLocationState | null
    const previousSearch = state?.search ?? ''

    const backUrl = previousSearch
        ? `/dictionary?q=${encodeURIComponent(previousSearch)}`
        : '/dictionary'

    const [vocabulary, setVocabulary] = useState<Vocabulary | null>(null)
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')

    useEffect(() => {
        let cancelled = false

        async function loadVocabulary() {
            setLoading(true)
            setError('')
            setVocabulary(null)

            const vocabularyId = Number(id)

            if (!Number.isInteger(vocabularyId) || vocabularyId <= 0) {
                setError('ID từ vựng không hợp lệ.')
                setLoading(false)
                return
            }

            try {
                const data = await getVocabularyById(vocabularyId)

                if (!cancelled) {
                    setVocabulary(data)
                }
            } catch (err) {
                if (!cancelled) {
                    setError(
                        err instanceof Error
                            ? err.message
                            : 'Có lỗi khi tải từ vựng.',
                    )
                }
            } finally {
                if (!cancelled) {
                    setLoading(false)
                }
            }
        }

        void loadVocabulary()

        return () => {
            cancelled = true
        }
    }, [id])

    return (
        <main className="container">
            <Link to={backUrl} className="back-link">
                ← Quay lại từ điển
            </Link>

            {loading && <p>Đang tải chi tiết từ vựng...</p>}

            {error && <p className="error">{error}</p>}

            {vocabulary && (
                <article className="vocabulary-card detail-card">
                    <h1>{vocabulary.word}</h1>

                    <p className="reading">
                        {vocabulary.readings.join('、') || vocabulary.word}
                    </p>

                    {vocabulary.jlptLevel && (
                        <span className="jlpt">
                            JLPT N{vocabulary.jlptLevel}
                        </span>
                    )}

                    {vocabulary.kanjiForms.length > 0 && (
                        <section className="detail-section">
                            <h2>Cách viết Kanji</h2>
                            <div className="tag-list">
                                {vocabulary.kanjiForms.map((form) => (
                                    <span key={form} className="tag">
                                        {form}
                                    </span>
                                ))}
                            </div>
                        </section>
                    )}

                    <section className="detail-section">
                        <h2>Cách đọc</h2>
                        <div className="tag-list">
                            {vocabulary.readings.map((reading) => (
                                <span key={reading} className="tag">
                                    {reading}
                                </span>
                            ))}
                        </div>
                    </section>

                    <section className="detail-section">
                        <h2>Nghĩa của từ</h2>

                        {vocabulary.senses.map((sense, index) => (
                            <div key={sense.order} className="detail-sense">
                                <h3>Nghĩa {index + 1}</h3>

                                {sense.vietnameseMeanings.length > 0 && (
                                    <div>
                                        <strong>Tiếng Việt</strong>
                                        <ul>
                                            {sense.vietnameseMeanings.map((meaning, i) => (
                                                <li key={i}>{meaning}</li>
                                            ))}
                                        </ul>
                                    </div>
                                )}

                                {sense.englishMeanings.length > 0 && (
                                    <div>
                                        <strong>English</strong>
                                        <ul>
                                            {sense.englishMeanings.map((meaning, i) => (
                                                <li key={i}>{meaning}</li>
                                            ))}
                                        </ul>
                                    </div>
                                )}
                            </div>
                        ))}
                    </section>

                    <ExampleSentences keyword={vocabulary.word} limit={5} />
                </article>

            )}
        </main>
    )
}