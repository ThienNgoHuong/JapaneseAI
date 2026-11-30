import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { kanjiStudyWords, type StudyWord } from '../api/kanjiStudyApi'
import LoadingSpinner from './LoadingSpinner'
import './KanjiVocabulary.css'

function Words({ literal }: { literal: string }) {
  const [offset, setOffset] = useState(0)
  const [retry, setRetry] = useState(0)
  const [result, setResult] = useState<{ items: StudyWord[]; hasMore: boolean; offset: number; retry: number; error?: string }>({ items: [], hasMore: false, offset: -1, retry: -1 })
  useEffect(() => {
    const controller = new AbortController()
    void kanjiStudyWords(literal, offset, controller.signal).then(data => {
      if (!controller.signal.aborted) setResult(previous => ({ items: offset ? [...previous.items, ...data.items] : data.items, hasMore: data.hasMore, offset, retry }))
    }).catch(error => {
      if (!controller.signal.aborted) setResult(previous => ({ ...previous, offset, retry, error: error instanceof Error ? error.message : 'Không tải được từ vựng.' }))
    })
    return () => controller.abort()
  }, [literal, offset, retry])
  const pending = result.offset !== offset || result.retry !== retry
  return <section className="kanji-info-card kanji-vocabulary" aria-busy={pending}>
    <h2>Từ vựng chứa {literal}</h2><p className="kanji-vocabulary-intro">Học cách dùng chữ qua từ vựng.</p>
    <div className="kanji-vocabulary-list">{result.items.map(word => <Link key={word.id} to={`/dictionary/${word.id}`} className="kanji-vocabulary-word">
      <div><strong lang="ja">{word.kanjiForms.find(form => form.includes(literal)) ?? word.word}</strong>{word.jlptLevel && <span className="kanji-word-level">N{word.jlptLevel}</span>}<span lang="ja" className="kanji-word-reading">{word.readings.join('・') || 'Chưa có âm đọc'}</span></div>
      <div><p>{word.vietnameseMeanings.join('; ') || 'Chưa có nghĩa tiếng Việt'}</p><p className="kanji-word-english">{word.englishMeanings.join('; ') || 'Chưa có nghĩa tiếng Anh'}</p></div>
    </Link>)}</div>
    {pending && <LoadingSpinner label="Đang tải từ vựng…" />}
    {!pending && result.error && <div role="alert"><p>{result.error}</p><button onClick={() => setRetry(value => value + 1)}>Thử lại từ vựng</button></div>}
    {!pending && !result.error && !result.items.length && <p>Chưa tìm thấy từ vựng chứa chữ này.</p>}
    {!pending && !result.error && result.hasMore && <button className="kanji-vocabulary-more" onClick={() => setOffset(result.items.length)}>Xem thêm từ vựng</button>}
  </section>
}
export default function KanjiVocabulary({ literal }: { literal: string }) { return <Words key={literal} literal={literal} /> }
