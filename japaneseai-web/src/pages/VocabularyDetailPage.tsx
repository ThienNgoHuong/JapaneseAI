import { NotebookButton } from '../components/NotebookComposer'
import PageFeedback from '../components/PageFeedback'
import { translate as t, useUiLanguage } from '../i18n/language'
import { useMeaningLanguage } from '../components/MeaningLanguage'
import { SkeletonDetail } from '../components/LoadingSkeleton'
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
  useUiLanguage();

    const meanings = useMeaningLanguage()
    const { id } = useParams()
    const [searchParams] = useSearchParams()
    const search = searchParams.get('q')?.trim() ?? ''
    const [vocabulary, setVocabulary] = useState<Vocabulary | null>(null)
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')
    const [attempt, setAttempt] = useState(0)
    const numericId = Number(id)
    const validId = Number.isInteger(numericId) && numericId > 0

    useEffect(() => {
        const controller = new AbortController()

        async function loadVocabulary() {
            setLoading(true)
            setError('')
            setVocabulary(null)

            if (!validId) {
                setError(t('ID từ vựng không hợp lệ.'))
                setLoading(false)
                return
            }

            try {
                const data = await getVocabularyById(numericId, controller.signal)

                if (!controller.signal.aborted) {
                    setVocabulary(data)
                }
            } catch (err) {
                if (!controller.signal.aborted) {
                    setError(
                        err instanceof Error
                            ? err.message
                            : t('Có lỗi khi tải từ vựng.'),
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
    }, [numericId, validId, attempt])

    return (
        <main id="main-content" className="container" tabIndex={-1}>
            {error && <PageFeedback headingLevel={1} title="Không tải được nội dung" description={error} onRetry={() => setAttempt(value => value + 1)} />}

            {!error && (
                <div className="vocabulary-detail-layout">
                    <div className="vocabulary-detail-main" aria-busy={loading}>
                      {loading && <SkeletonDetail label={t("Đang tải chi tiết từ vựng...")} />}
                      {vocabulary && <>
                      <article className="vocabulary-card detail-card vocabulary-detail-card">
                        <header className="vocabulary-detail-header">
                          <div className="vocabulary-identity">
                            <h1 lang="ja">{vocabulary.word}</h1>
                            <p className="reading" lang="ja">{vocabulary.readings.join('、') || vocabulary.word}</p>

                            {vocabulary.jlptLevel && <span className="jlpt">JLPT N{vocabulary.jlptLevel}</span>}
                          </div>
                          <div className="detail-card-action"><NotebookButton draft={{word:vocabulary.word,kind:"vocabulary",sourceId:String(vocabulary.id),reading:vocabulary.readings.join('・'),vietnamese:vocabulary.senses.flatMap(x=>x.vietnameseMeanings).join('; '),english:vocabulary.senses.flatMap(x=>x.englishMeanings).join('; ')}}/><FlashcardButton draft={vocabularyDraft(vocabulary)} /></div>
                        </header>
                        <div className="vocabulary-information-grid">
                          <div className="vocabulary-facts">
                            {vocabulary.kanjiForms.length > 0 && <section className="detail-section">
                              <h2>{t('Cách viết Kanji')}</h2>
                              <div className="tag-list">{vocabulary.kanjiForms.map(form => <span key={form} className="tag" lang="ja">{form}</span>)}</div>
                            </section>}
                            <section className="detail-section">
                              <h2>{t('Cách đọc')}</h2>
                              <div className="tag-list">{vocabulary.readings.map(reading => <span key={reading} className="tag" lang="ja">{reading}</span>)}</div>
                            </section>
                          </div>
                          <section className="detail-section vocabulary-meanings">
                            <h2>{t('Nghĩa của từ')}</h2>
                            {vocabulary.senses.map((sense,index) => <div key={sense.order} className="detail-sense">
                              <h3>{t('Nghĩa')} {index+1}</h3>
                              <ul>{meanings(sense).map((meaning,i) => <li key={i}>{meaning}</li>)}</ul>
                            </div>)}
                          </section>
                        </div>
                      </article>
                      <div className="detail-examples"><ExampleSentences keyword={vocabulary.word} limit={5} /></div>
                      </>}
                    </div>

                    {validId && (
                      <div className="vocabulary-detail-sidebar">
                          {vocabulary && <RelatedKanji word={vocabulary.word} />}
                          <RelatedSearchCard mode="vocabulary" vocabularyId={numericId} sourceLabel={vocabulary?.word} query={search || vocabulary?.word || ''} />
                      </div>
                    )}
                </div>
            )}
        </main>
    )
}
