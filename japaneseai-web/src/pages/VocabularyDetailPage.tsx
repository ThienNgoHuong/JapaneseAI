import LoadingSpinner from '../components/LoadingSpinner'
import { FlashcardButton } from '../components/FlashcardComposer'
import { vocabularyDraft } from '../api/flashcardsApi'
import { useEffect, useState } from 'react'
import { useParams, useSearchParams } from 'react-router-dom'
import {
    getVocabularyById,
    type Vocabulary,
} from '../api/vocabularyApi'
import ExampleSentences from '../components/ExampleSentences'

import RelatedKanji from '../components/RelatedKanji'
import RelatedSearchCard from '../components/RelatedSearchCard'

export default function VocabularyDetailPage() {
    const { id } = useParams()
    const [searchParams] = useSearchParams()
    const search = searchParams.get('q')?.trim() ?? ''
    const [vocabulary, setVocabulary] = useState<Vocabulary | null>(null)
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')

    useEffect(() => {
        const controller = new AbortController()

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
                const data = await getVocabularyById(vocabularyId, controller.signal)

                if (!controller.signal.aborted) {
                    setVocabulary(data)
                }
            } catch (err) {
                if (!controller.signal.aborted) {
                    setError(
                        err instanceof Error
                            ? err.message
                            : 'Có lỗi khi tải từ vựng.',
                    )
                }
            } finally {
                if (!controller.signal.aborted) {
                    setLoading(false)
                }
            }
        }

        void loadVocabulary()

        return () => {
            controller.abort()
        }
    }, [id])

    return (
        <main id="main-content" className="container" tabIndex={-1}>

            {loading && <p><LoadingSpinner label="Đang tải chi tiết từ vựng..." /></p>}

            {error && <p className="error">{error}</p>}

            {vocabulary && (
                <div className="vocabulary-detail-layout">
                    <article className="vocabulary-card detail-card">
                        <h1>{vocabulary.word}</h1>

                        <FlashcardButton draft={vocabularyDraft(vocabulary)} />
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
                            <ExampleSentences keyword={vocabulary.word} limit={5} />
                        </section>


                    </article>

                    <div className="vocabulary-detail-sidebar">
                        <RelatedKanji
                            word={vocabulary.word}
                            showStrokeOrder={true}
                        />
                        <RelatedSearchCard mode="vocabulary" vocabularyId={vocabulary.id} sourceLabel={vocabulary.word} query={search || vocabulary.word} />
                    </div>
                </div>
            )}
        </main>
    )
}
