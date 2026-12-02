import LoadingSpinner from '../components/LoadingSpinner'
import { FlashcardButton } from '../components/FlashcardComposer'

import { useEffect, useState } from 'react'
import { useLocation, useParams } from 'react-router-dom'
import { getKanjiByLiteral, type Kanji } from '../api/kanjiApi'
import KanjiStrokeOrder from '../components/KanjiStrokeOrder'
import ExampleSentences from '../components/ExampleSentences'
import KanjiVocabulary from '../components/KanjiVocabulary'
import RelatedKanji from '../components/RelatedKanji'
import RelatedSearchCard from '../components/RelatedSearchCard'

export default function KanjiDetailPage() {
    const { literal } = useParams<{ literal: string }>()
    const location = useLocation()

    const search =
        new URLSearchParams(location.search).get('q') ??
        (location.state as { search?: string } | null)?.search ?? ''

    const [kanji, setKanji] = useState<Kanji | null>(null)
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')

    useEffect(() => {
        if (!literal) {
            setLoading(false)
            setError('Không tìm thấy Kanji.')
            return
        }

        const controller = new AbortController()

        setLoading(true)
        setError('')

        getKanjiByLiteral(literal, controller.signal)
            .then(data => {
                if (!controller.signal.aborted) {
                    setKanji(data)
                }
            })
            .catch(err => {
                if (!controller.signal.aborted) {
                    setError(
                        err instanceof Error
                            ? err.message
                            : 'Không thể tải chi tiết Kanji.'
                    )
                }
            })
            .finally(() => {
                if (!controller.signal.aborted) {
                    setLoading(false)
                }
            })

        return () => controller.abort()
    }, [literal])

    const pending = loading || (!error && kanji?.literal !== literal)

    return (
        <main id="main-content" className="container kanji-detail-page" tabIndex={-1}>
            <div className="kanji-page-layout">
                <div className="kanji-page-main" aria-busy={pending}>
                    {pending && (
                        <div className={`kanji-info-card kanji-detail-loading${kanji ? ' is-overlay' : ''}`}><LoadingSpinner label="Đang tải Kanji..." /></div>
                    )}
                    {error && <p className="error" role="alert">{error}</p>}
                    {kanji && !error && (
                    <div className="kanji-detail-content" aria-hidden={pending} inert={pending}>
                        <header className="kanji-hero">
                            <div className="kanji-hero-character">
                                {kanji.literal}
                            </div>

                            <div className="kanji-hero-info">
                                <span className="kanji-eyebrow">
                                    KANJI DICTIONARY
                                </span>

                                <h1>
                                    {kanji.sinoVietnameseReadings.join(', ') ||
                                        'Chưa có âm Hán Việt'}
                                </h1>

                                <p className="kanji-hero-meaning">
                                    {kanji.englishMeanings.join('; ') ||
                                        'Chưa có nghĩa tiếng Anh'}
                                </p>

                                <FlashcardButton draft={{front:kanji.literal,back:[kanji.vietnameseMeanings.join('; '),kanji.englishMeanings.join('; '),kanji.onReadings.length?`On: ${kanji.onReadings.join('・')}`:'',kanji.kunReadings.length?`Kun: ${kanji.kunReadings.join('・')}`:'',kanji.nanoriReadings.length?`Nanori: ${kanji.nanoriReadings.join('・')}`:''].filter(Boolean).join('\n'),reading:kanji.sinoVietnameseReadings.join(' · '),sourceKind:'kanji',sourceId:kanji.literal,sourceLabel:kanji.literal}} />
                                <div className="kanji-meta">
                                    <span>
                                        <strong>{kanji.strokeCount || '—'}</strong>
                                        Số nét
                                    </span>
                                    <span>
                                        <strong>
                                            {kanji.jlptLevel
                                                ? `N${kanji.jlptLevel}`
                                                : '—'}
                                        </strong>
                                        JLPT
                                    </span>
                                    <span>
                                        <strong>{kanji.grade ?? '—'}</strong>
                                        Grade
                                    </span>
                                    <span>
                                        <strong>{kanji.frequency ?? '—'}</strong>
                                        Frequency
                                    </span>
                                </div>
                            </div>
                        </header>

                        <div className="kanji-detail-grid">
                            <section className="kanji-info-card">
                                <KanjiStrokeOrder
                                    key={kanji.literal}
                                    literal={kanji.literal}
                                />
                            </section>

                            <section className="kanji-info-card">
                                <h2>Âm đọc tiếng Nhật</h2>

                                <div className="kanji-reading-group">
                                    <h3>音読み — Âm On</h3>
                                    <p>
                                        {kanji.onReadings.join('、') ||
                                            'Chưa có dữ liệu'}
                                    </p>
                                </div>

                                <div className="kanji-reading-group">
                                    <h3>訓読み — Âm Kun</h3>
                                    <p>
                                        {kanji.kunReadings.join('、') ||
                                            'Chưa có dữ liệu'}
                                    </p>
                                </div>

                                <div className="kanji-reading-group">
                                    <h3>名乗り — Nanori</h3>
                                    <p>
                                        {kanji.nanoriReadings.join('、') ||
                                            'Chưa có dữ liệu'}
                                    </p>
                                </div>
                            </section>
                        </div>

                        <section className="kanji-info-card kanji-meaning-card">
                            <h2>Nghĩa của Kanji</h2>

                            <div className="kanji-meaning-section">
                                <h3>Tiếng Việt</h3>
                                <p>
                                    {kanji.vietnameseMeanings.join('; ') ||
                                        'Chưa có dữ liệu tiếng Việt'}
                                </p>
                            </div>

                            <div className="kanji-meaning-section">
                                <h3>English</h3>
                                <p>
                                    {kanji.englishMeanings.join('; ') ||
                                        'Chưa có dữ liệu'}
                                </p>
                            </div>

                        </section>
                        <KanjiVocabulary literal={kanji.literal} />
                        <section className="kanji-info-card kanji-meaning-card">
                            <ExampleSentences keyword={kanji.literal} limit={5} />
                        </section>
                    </div>
                    )}
                </div>
                <div className="kanji-page-sidebar">
                    <RelatedKanji
                        word={search || literal || ''}
                        title="Kanji liên quan"
                        selectedLiteral={literal}
                    />
                    {search.trim() && <RelatedSearchCard mode="kanji" query={search.trim()} />}
                </div>
            </div>
        </main>
    )
}
