import ActionButton from './ActionButton'
import { translate as t, useUiLanguage } from '../i18n/language'
import { useMeaningLanguage } from './MeaningLanguage'
import LoadingSpinner from './LoadingSpinner'
import { SkeletonRows } from './LoadingSkeleton'
import { useEffect, useRef, useState } from 'react'
import { Link, useLocation } from 'react-router-dom'
import type { Vocabulary } from '../api/vocabularyApi'
import type { Kanji } from '../api/kanjiApi'
import { getCachedJson } from '../api/requestCache'
import './RelatedSearchCard.css'

type Item = { id: string; title: string; reading: string; value: Kanji | Vocabulary }

export default function RelatedSearchCard({ mode, query, vocabularyId, sourceLabel, title }: { mode: 'vocabulary' | 'kanji'; query: string; vocabularyId?: number; sourceLabel?: string; title?: string }) {
  useUiLanguage();

  const meanings = useMeaningLanguage()
  const [items, setItems] = useState<Item[]>([])
  const [hasMore, setHasMore] = useState(false)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [revision, setRevision] = useState(0)
  const requestRef = useRef<AbortController | null>(null)
  const busyRef = useRef(false)
  const location = useLocation()
  const base = mode === 'kanji' ? '/kanji' : '/dictionary'

  async function load(offset: number, signal: AbortSignal) {
    const endpoint = mode === 'kanji' ? '/api/kanji/search' : '/api/vocabularies/search/v2'
    const url = mode === 'vocabulary' && vocabularyId
      ? `/api/vocabularies/${vocabularyId}/related?limit=11&offset=${offset}`
      : offset === 0
      ? `${endpoint}?q=${encodeURIComponent(query)}&limit=20`
      : `${endpoint}?q=${encodeURIComponent(query)}&limit=11&offset=${offset}`
    const data = await getCachedJson<Kanji[] | Vocabulary[]>(url, t('Không tải được kết quả liên quan.'), signal)
    const next = data.slice(0, 10).map((value): Item => 'literal' in value
      ? { id: value.literal, title: value.literal, reading: value.sinoVietnameseReadings.join(', '),
          value }
      : { id: String(value.id), title: value.word, reading: value.readings.join('、'),
          value })
    if (signal.aborted) return
    setItems(current => offset === 0 ? next : [...current, ...next])
    setHasMore(data.length > 10)
  }

  useEffect(() => {
    requestRef.current?.abort()
    const controller = new AbortController()
    requestRef.current = controller
    busyRef.current = true
    setItems([])
    setHasMore(false)
    setError('')
    setLoading(true)
    void load(0, controller.signal).catch(() => {
      if (!controller.signal.aborted) setError(t('Không tải được kết quả liên quan.'))
    }).finally(() => {
      if (!controller.signal.aborted) { setLoading(false); busyRef.current = false }
    })
    return () => { requestRef.current?.abort() }
    // A committed search starts a new page sequence.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [mode, query, vocabularyId, revision])

  async function more() {
    if (busyRef.current) return
    busyRef.current = true
    const controller = new AbortController()
    requestRef.current = controller
    setLoading(true)
    setError('')
    try { await load(items.length, controller.signal) }
    catch { if (!controller.signal.aborted) setError(t('Không tải được kết quả liên quan.')) }
    finally { if (!controller.signal.aborted) { setLoading(false); busyRef.current = false } }
  }

  const heading = title ?? (mode === 'kanji' ? 'Kanji liên quan' : 'Từ vựng liên quan')
  return <aside className="related-search-card" aria-label={t(heading)} aria-busy={loading}>
    <h2>{t(heading)}</h2>
    <p className="related-search-query">{vocabularyId ? t("Cùng phần đầu cách đọc với “{0}”", [sourceLabel ?? query]) : t("Kết quả cho “{0}”", [query])}</p>
    <ul>{items.map(item => {
      const meaning = ('senses' in item.value ? item.value.senses.flatMap(meanings) : meanings(item.value)).slice(0, 2).join('; ')
      const path = `${base}/${encodeURIComponent(item.id)}`
      return <li key={item.id}><Link to={`${path}?q=${encodeURIComponent(query)}`}
        aria-current={location.pathname === path ? 'page' : undefined}>
        <strong lang="ja">{item.title}</strong>
        {item.reading && <span>{item.reading}</span>}
        {meaning && <small>{meaning}</small>}
      </Link></li>
    })}</ul>
    {!loading && !error && items.length === 0 && <p>{t("Không có kết quả liên quan.")}</p>}
    {error && <p role="alert">{t(error)}</p>}
    {loading && (items.length ? <LoadingSpinner size="sm" label={t("Đang tải…")} /> : <SkeletonRows rows={3} compact label={t("Đang tải…")} />)}
    {!loading && (hasMore || error) && <ActionButton icon={error?'retry':'next'} type="button"
      onClick={() => { if (items.length) void more(); else setRevision(value => value + 1) }}>
      {error ? t('Thử lại') : t('Xem thêm')}
    </ActionButton>}
  </aside>
}
