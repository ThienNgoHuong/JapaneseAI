import { NotebookButton } from '../components/NotebookComposer'
import PageFeedback from '../components/PageFeedback'
import { translate as t, useUiLanguage } from '../i18n/language'
import { useMeaningLanguage } from '../components/MeaningLanguage'
import LoadingSpinner from '../components/LoadingSpinner'
import { SkeletonDetail } from '../components/LoadingSkeleton'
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
  useUiLanguage();

    const meanings = useMeaningLanguage()
    const { literal } = useParams<{ literal: string }>()
    const location = useLocation()

    const search =
        new URLSearchParams(location.search).get('q') ??
        (location.state as { search?: string } | null)?.search ?? ''

    const [kanji, setKanji] = useState<Kanji | null>(null)
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')
    const [attempt, setAttempt] = useState(0)

    useEffect(() => {
        if (!literal) {
            setLoading(false)
            setError(t('Không tìm thấy Kanji.'))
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
                            : t('Không thể tải chi tiết Kanji.')
                    )
                }
            })
            .finally(() => {
                if (!controller.signal.aborted) {
                    setLoading(false)
                }
            })

        return () => controller.abort()
    }, [literal, attempt])

    const pending = loading || (!error && kanji?.literal !== literal)

    return (
        <main id="main-content" className="container kanji-detail-page" tabIndex={-1}>
            <div className="kanji-page-layout">
                <div className="kanji-page-main" aria-busy={pending}>
                    {pending && (
                        kanji
                            ? <div className="kanji-info-card kanji-detail-loading is-overlay"><LoadingSpinner label={t("Đang tải Kanji...")} /></div>
                            : <SkeletonDetail label={t("Đang tải Kanji...")} />
                    )}
                    {error && <PageFeedback headingLevel={1} title="Không tải được nội dung" description={error} onRetry={() => setAttempt(value => value + 1)} />}
                    {kanji && !error && (
                    <div className="kanji-detail-content" aria-hidden={pending} inert={pending}>
                        <header className="kanji-hero">
                            <div className="kanji-hero-character">
                                {kanji.literal}
                            </div>

                            <div className="kanji-hero-info">
                                <span className="kanji-eyebrow">{t("KANJI DICTIONARY")} </span>

                                <h1>
                                    {kanji.sinoVietnameseReadings.join(', ') ||
                                        t('Chưa có âm Hán Việt')}
                                </h1>

                                <p className="kanji-hero-meaning">
                                    {meanings(kanji).join('; ') ||
                                        t('Chưa có nghĩa')}
                                </p>

                                <div className="kanji-meta">
                                    <span>
                                        <strong>{kanji.strokeCount || '—'}</strong>{t("Số nét")} </span>
                                    <span>
                                        <strong>
                                            {kanji.jlptLevel
                                                ? `N${kanji.jlptLevel}`
                                                : '—'}
                                        </strong>
                                        JLPT
                                    </span>
                                </div>
                            </div>
                            <div className="detail-card-action"><NotebookButton draft={{word:kanji.literal,kind:"kanji",sourceId:kanji.literal,reading:kanji.sinoVietnameseReadings.join('・'),vietnamese:kanji.vietnameseMeanings.join('; '),english:kanji.englishMeanings.join('; ')}}/><FlashcardButton draft={{front:kanji.literal,back:[kanji.vietnameseMeanings.join('; '),kanji.englishMeanings.join('; '),kanji.onReadings.length?`On: ${kanji.onReadings.join('・')}`:'',kanji.kunReadings.length?`Kun: ${kanji.kunReadings.join('・')}`:'',kanji.nanoriReadings.length?`Nanori: ${kanji.nanoriReadings.join('・')}`:''].filter(Boolean).join('\n'),reading:kanji.sinoVietnameseReadings.join(' · '),sourceKind:'kanji',sourceId:kanji.literal,sourceLabel:kanji.literal}} /></div>
                        </header>

                        <div className="kanji-detail-grid">
                            <section className="kanji-info-card">
                                <KanjiStrokeOrder
                                    key={kanji.literal}
                                    literal={kanji.literal}
                                />
                            </section>

                            <section className="kanji-info-card">
                                <h2>{t("Âm đọc tiếng Nhật")}</h2>

                                <div className="kanji-reading-group">
                                    <h3>{t("音読み — Âm On")}</h3>
                                    <p>
                                        {kanji.onReadings.join('、') ||
                                            t('Chưa có dữ liệu')}
                                    </p>
                                </div>

                                <div className="kanji-reading-group">
                                    <h3>{t("訓読み — Âm Kun")}</h3>
                                    <p>
                                        {kanji.kunReadings.join('、') ||
                                            t('Chưa có dữ liệu')}
                                    </p>
                                </div>

                                <div className="kanji-reading-group">
                                    <h3>名乗り — Nanori</h3>
                                    <p>
                                        {kanji.nanoriReadings.join('、') ||
                                            t('Chưa có dữ liệu')}
                                    </p>
                                </div>
                            </section>
                        </div>

                        <section className="kanji-info-card kanji-meaning-card">
                            <h2>{t("Nghĩa của Kanji")}</h2>

                            <div className="kanji-meaning-section"><p>{meanings(kanji).join('; ') || t('Chưa có nghĩa')}</p></div>
                        </section>
                        <KanjiVocabulary literal={kanji.literal} />
                        <section className="detail-examples">
                            <ExampleSentences keyword={kanji.literal} limit={5} />
                        </section>
                    </div>
                    )}
                </div>
                <div className="kanji-page-sidebar">
                    <RelatedKanji
                        word={search || literal || ''}
                        title={t("Kanji liên quan")}
                        selectedLiteral={literal}
                    />
                    {search.trim() && <RelatedSearchCard mode="kanji" query={search.trim()} title="Kết quả tìm kiếm liên quan" />}
                </div>
            </div>
        </main>
    )
}
