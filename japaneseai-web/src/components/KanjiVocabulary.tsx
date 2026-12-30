import ActionButton from './ActionButton'
import { translate as t, useUiLanguage } from '../i18n/language'
import { useMeaningLanguage } from './MeaningLanguage'
import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { kanjiStudyWords, type StudyWord } from '../api/kanjiStudyApi'
import LoadingSpinner from './LoadingSpinner'
import { SkeletonRows } from './LoadingSkeleton'
import './KanjiVocabulary.css'

function Words({ literal }: { literal: string }) {
  useUiLanguage();

  const meanings = useMeaningLanguage()
  const [offset, setOffset] = useState(0)
  const [retry, setRetry] = useState(0)
  const [result, setResult] = useState<{ items: StudyWord[]; hasMore: boolean; offset: number; retry: number; error?: string }>({ items: [], hasMore: false, offset: -1, retry: -1 })
  useEffect(() => {
    const controller = new AbortController()
    void kanjiStudyWords(literal, offset, controller.signal).then(data => {
      if (!controller.signal.aborted) setResult(previous => ({ items: offset ? [...previous.items, ...data.items] : data.items, hasMore: data.hasMore, offset, retry }))
    }).catch(error => {
      if (!controller.signal.aborted) setResult(previous => ({ ...previous, offset, retry, error: error instanceof Error ? error.message : t('Không tải được từ vựng.') }))
    })
    return () => controller.abort()
  }, [literal, offset, retry])
  const pending = result.offset !== offset || result.retry !== retry
  return <section className="kanji-info-card kanji-vocabulary" aria-busy={pending}>
    <h2>{t("Từ vựng chứa")} {literal}</h2><p className="kanji-vocabulary-intro">{t("Học cách dùng chữ qua từ vựng.")}</p>
    {result.items.length > 0 && <div className="kanji-vocabulary-list">{result.items.map(word => <Link key={word.id} to={`/dictionary/${word.id}`} className="kanji-vocabulary-word">
      <div><strong lang="ja">{word.kanjiForms.find(form => form.includes(literal)) ?? word.word}</strong>{word.jlptLevel && <span className="kanji-word-level">N{word.jlptLevel}</span>}<span lang="ja" className="kanji-word-reading">{word.readings.join('・') || t('Chưa có âm đọc')}</span></div>
      <div><p>{meanings(word).join('; ') || t('Chưa có nghĩa')}</p></div>
    </Link>)}</div>}
    {pending && (result.items.length ? <LoadingSpinner size="sm" label={t("Đang tải từ vựng…")} /> : <SkeletonRows rows={4} compact label={t("Đang tải từ vựng…")} />)}
    {!pending && result.error && <div role="alert"><p>{t(result.error)}</p><ActionButton icon="retry" onClick={() => setRetry(value => value + 1)}>{t("Thử lại từ vựng")}</ActionButton></div>}
    {!pending && !result.error && !result.items.length && <p>{t("Chưa tìm thấy từ vựng chứa chữ này.")}</p>}
    {!pending && !result.error && result.hasMore && <ActionButton icon="next" className="kanji-vocabulary-more" onClick={() => setOffset(result.items.length)}>{t("Xem thêm từ vựng")}</ActionButton>}
  </section>
}
export default function KanjiVocabulary({ literal }: { literal: string }) {
  useUiLanguage();
  return <Words key={literal} literal={literal} />
}
