import FilterSelect from './FilterSelect'
import ActionButton, { ActionLink } from './ActionButton'
import { translate as t, useUiLanguage } from '../i18n/language'
import { useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { kanjiStudyPage, type StudyItem, type StudyPage } from '../api/kanjiStudyApi'
import LoadingSpinner from './LoadingSpinner'
import { SkeletonBoard } from './LoadingSkeleton'
import './KanjiStudy.css'

const levelNumbers = [5,4,3,2,1,0]
const levelLabel = (level: number) => level === 0 ? t('Chưa phân cấp') : `N${level}`
function Results({ level, query, sort, reading, onMetadata, onPractice, practiceSymbol, onPracticeItems }: { level: number; query: string; sort: string; reading: boolean; onMetadata: (levels: StudyPage['levels']) => void; onPractice?:(symbol:string)=>void; practiceSymbol?:string; onPracticeItems?:(items:string[])=>void }) {
  useUiLanguage();

  const [offset, setOffset] = useState(0)
  const [retry, setRetry] = useState(0)
  const [result, setResult] = useState<{ items: StudyItem[]; total: number; hasMore: boolean; offset: number; retry: number; error?: string }>({ items: [], total: 0, hasMore: false, offset: -1, retry: -1 })
  useEffect(() => {
    const controller = new AbortController()
    const timer = setTimeout(() => {
      void kanjiStudyPage(level, query, sort, offset, controller.signal).then(data => {
        if (!controller.signal.aborted) { onMetadata(data.levels); setResult(previous => ({ items: offset ? [...previous.items, ...data.items] : data.items, total: data.total, hasMore: data.hasMore, offset, retry })) }
      }).catch(error => {
        if (!controller.signal.aborted) setResult(previous => ({ ...previous, offset, retry, error: error instanceof Error ? error.message : t('Không tải được Kanji.') }))
      })
    }, query ? 250 : 0)
    return () => { clearTimeout(timer); controller.abort() }
  }, [level, query, sort, offset, retry, onMetadata])
  useEffect(()=>{onPracticeItems?.(result.items.filter(item=>item.available).map(item=>item.literal))},[result.items,onPracticeItems])
  const pending = result.offset !== offset || result.retry !== retry
  return <section aria-busy={pending} aria-label={t("Danh sách Kanji {0}", [levelLabel(level)])}>
    <div className="kanji-study-heading"><div className="kanji-study-title"><h2>{level === 0 ? t('Chưa phân cấp') : `JLPT N${level}`}</h2><span>{!pending || result.items.length ? t("{0} chữ", [result.total]) : ''}</span></div><span>{result.items.length > 0 && `${result.items.length}/${result.total}`}</span></div>
    {result.items.length > 0 && <div className="kanji-study-grid">{result.items.map(item => {
      const allReadings = reading ? [...(item.kanji?.onReadings ?? []), ...(item.kanji?.kunReadings ?? [])] : (item.kanji?.sinoVietnameseReadings ?? [])
      const subtitle = allReadings[0]
      const content = <><span lang="ja" className="study-kanji-symbol">{item.literal}</span><span className="study-kanji-meaning">{subtitle || (item.available ? (reading ? t('Chưa có âm đọc') : t('Chưa có âm Hán Việt')) : t('Chưa có trong từ điển'))}</span></>
      if(onPractice&&item.available)return <button type="button" key={item.literal} className="study-kanji-tile card" aria-pressed={practiceSymbol===item.literal} aria-label={t('Luyện viết {0}',[item.literal])} onClick={()=>onPractice(item.literal)}>{content}</button>
      return item.available ? <Link key={item.literal} to={`/kanji/${encodeURIComponent(item.literal)}`} title={`${item.literal} · ${allReadings.join(' · ')}`} aria-label={t("Học chữ {0}", [item.literal])} className="study-kanji-tile card">{content}</Link> : <div key={item.literal} className="study-kanji-tile is-unavailable">{content}</div>
    })}</div>}
    {pending && (result.items.length ? <LoadingSpinner variant="section" label={t("Đang tải Kanji…")} /> : <SkeletonBoard label={t("Đang tải Kanji…")} />)}
    {!pending && result.error && <div role="alert" className="scripts-feedback"><p>{t(result.error)}</p><ActionButton icon="retry" onClick={() => setRetry(value => value + 1)}>{t("Thử lại Kanji")}</ActionButton></div>}
    {!pending && !result.error && !result.items.length && <p className="scripts-feedback">{t("Không tìm thấy chữ phù hợp trong nhóm")} {levelLabel(level)}{t(". Hãy thử cấp độ hoặc từ khóa khác.")}</p>}
    {!pending && !result.error && result.hasMore && <ActionButton icon="next" className="kanji-study-more" onClick={() => setOffset(result.items.length)}>{t("Xem thêm Kanji")}</ActionButton>}
  </section>
}

export default function KanjiStudy({ queryParam = 'q', onPractice, practiceSymbol, onPracticeItems }: { queryParam?: string; onPractice?:(symbol:string)=>void; practiceSymbol?:string; onPracticeItems?:(items:string[])=>void }) {
  useUiLanguage();

  const [params, setParams] = useSearchParams()
  const requestedLevel = Number(params.get('level') ?? 5)
  const level = levelNumbers.includes(requestedLevel) ? requestedLevel : 5
  const query = (params.get(queryParam) ?? '').slice(0, 100)
  const sort = params.get('sort') === 'strokes' ? 'strokes' : 'common'
  const [reading, setReading] = useState(false)
  const [counts, setCounts] = useState<StudyPage['levels']>([])
  function change(key: string, value: string, replace = false) { const next = new URLSearchParams(params); if (value) next.set(key, value); else next.delete(key); setParams(next, { replace }) }
  return <div className="kanji-study">
    <div className="kanji-study-toolbar"><label className="kanji-study-search"><span>{t("Tìm trong cấp độ đang chọn")}</span><input type="search" maxLength={100} value={query} placeholder={t("Chữ Hán, nghĩa hoặc âm đọc…")} onChange={event => change(queryParam, event.target.value, true)} /></label>
      <div className="kanji-study-controls"><nav aria-label={t("Cấp độ JLPT")}>{levelNumbers.map(n => { const count = counts.find(x => x.level === n)?.count; const name = levelLabel(n); return <button key={n} aria-label={count === undefined ? name : `${name} ${count.toLocaleString('en-US')}`} aria-pressed={level === n} onClick={() => change('level', String(n))}>{name}<span>{count === undefined ? '…' : count.toLocaleString('en-US')}</span></button> })}</nav>
        <div className="kanji-study-options"><label className="kanji-study-sort"><span>{t("Sắp xếp")}</span><FilterSelect value={sort} onChange={event => change('sort', event.target.value)}><option value="common">{t("Độ phổ biến")}</option><option value="strokes">{t("Số nét")}</option></FilterSelect></label><ActionButton icon="eye" aria-pressed={reading} onClick={() => setReading(value => !value)}>{reading ? t('Hiện Hán Việt') : t('Hiện âm đọc')}</ActionButton></div></div>
    </div>
    <Results key={`${level}:${query}:${sort}`} level={level} query={query} sort={sort} reading={reading} onMetadata={setCounts} onPractice={onPractice} practiceSymbol={practiceSymbol} onPracticeItems={onPracticeItems} />
    <footer className="kanji-study-credit"><p>{t("Hiển thị toàn bộ Kanji trong database, nhóm theo cấp JLPT hiện có. Chọn chữ để xem âm đọc, nghĩa, nét viết và từ vựng liên quan.")}</p><ActionLink icon="external" to="/kanji">{t("Mở từ điển Kanji")}</ActionLink></footer>
  </div>
}
