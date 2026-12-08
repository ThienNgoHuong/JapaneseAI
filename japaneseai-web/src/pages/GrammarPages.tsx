import ActionButton, { ActionLink } from '../components/ActionButton'
import { translate as t, useUiLanguage } from '../i18n/language'
import LoadingSpinner from '../components/LoadingSpinner'
import { FlashcardButton } from '../components/FlashcardComposer'
import { useEffect, useState, type FormEvent } from 'react'
import { Link, useLocation, useParams, useSearchParams } from 'react-router-dom'
import { grammarDetail, grammarLevels, searchGrammars, type GrammarDetail, type GrammarLevel, type GrammarPage } from '../api/grammarApi'
import './GrammarPages.css'

function Attribution({ sourceUrl = 'https://hanabira.org', sourceName = 'Hanabira' }: { sourceUrl?: string; sourceName?: string }) {
  useUiLanguage();

  return <p className="grammar-attribution">{t("Nội dung từ")} <a href={sourceUrl} target="_blank" rel="noreferrer">{sourceName}</a>
    {' · '}<a href="https://creativecommons.org/licenses/by/4.0/" target="_blank" rel="noreferrer">CC BY 4.0</a>
    {' · '}<a href="https://hanabira.org" target="_blank" rel="noreferrer">hanabira.org</a></p>
}

function SearchForm({ query, onSubmit }: { query: string; onSubmit: (q: string) => void }) {
  useUiLanguage();

  const [value, setValue] = useState(query)
  function submit(event: FormEvent) { event.preventDefault(); onSubmit(value.trim()) }
  return <form className="grammar-search" onSubmit={submit} role="search" aria-label={t("Tìm ngữ pháp")}>
    <label htmlFor="grammar-query">{t("Tìm ngữ pháp")}</label>
    <div><input id="grammar-query" type="search" value={value} maxLength={100}
      placeholder={t("Mẫu ngữ pháp, romaji hoặc nghĩa tiếng Anh…")} onChange={e => setValue(e.target.value)} />
      <ActionButton icon="search" type="submit">{t("Tìm kiếm")}</ActionButton></div>
  </form>
}

export function GrammarListPage() {
  useUiLanguage();

  const [params, setParams] = useSearchParams()
  const rawLevel = Number(params.get('level') ?? 5)
  const level = Number.isInteger(rawLevel) && rawLevel >= 1 && rawLevel <= 5 ? rawLevel : 5
  const rawPage = Number(params.get('page') ?? 1)
  const page = Number.isInteger(rawPage) && rawPage >= 1 && rawPage <= 100000 ? rawPage : 1
  const query = (params.get('q') ?? '').slice(0, 100)
  const [retry, setRetry] = useState(0)
  const key = JSON.stringify([level, query, page, retry])
  const [result, setResult] = useState<{ key: string; levels?: GrammarLevel[]; data?: GrammarPage; error?: string }>({ key: '' })
  useEffect(() => {
    const controller = new AbortController()
    void Promise.all([grammarLevels(controller.signal), searchGrammars(level, query, page, controller.signal)])
      .then(([levels, data]) => { if (!controller.signal.aborted) setResult({ key, levels, data }) })
      .catch(error => { if (!controller.signal.aborted) setResult({ key, error: error instanceof Error ? error.message : t('Không tải được ngữ pháp.') }) })
    return () => controller.abort()
  }, [key, level, page, query])
  const loading = result.key !== key
  const data = !loading ? result.data : undefined
  function url(nextLevel: number, nextPage: number, q = query) {
    const next = new URLSearchParams({ level: String(nextLevel), page: String(nextPage) })
    if (q) next.set('q', q)
    return next
  }
  const context = url(level, page).toString()
  return <main id="main-content" className="container grammar-page" tabIndex={-1}>
    <div className="grammar-intro"><span className="grammar-eyebrow">{t("HỌC THEO CẤP ĐỘ")}</span><h1>{t("Grammars")}</h1>
      <p>{t("Từng cấu trúc nhỏ, một bước gần hơn với tiếng Nhật.")}</p></div>
    <nav className="grammar-levels" aria-label={t("Cấp độ JLPT")}>
      {[5, 4, 3, 2, 1].map(value => <Link key={value} to={`?${url(value, 1)}`} aria-current={value === level ? 'page' : undefined}>
        <strong>N{value}</strong><span>{result.levels?.find(item => item.level === value)?.count ?? '—'} {t("bài")}</span>
      </Link>)}
    </nav>
    <SearchForm key={`${query}:${page}:${level}`} query={query} onSubmit={q => setParams(url(level, 1, q))} />
    {loading && <LoadingSpinner className="grammar-loading-indicator" label={t("Đang tải ngữ pháp…")} />}
    {!loading && result.error && <div className="grammar-feedback" role="alert"><p>{t(result.error)}</p><ActionButton icon="retry" onClick={() => setRetry(r => r + 1)}>{t("Thử lại")}</ActionButton></div>}
    {data && <>
      <div className="grammar-results-heading"><h2>{t("Ngữ pháp JLPT N")}{level}</h2><span>{data.totalCount} {t("kết quả")}</span></div>
      {data.items.length === 0 ? <div className="grammar-feedback"><h3>{t("Chưa có kết quả phù hợp")}</h3><p>{t("Thử một mẫu ngữ pháp hoặc từ khóa khác.")}</p></div> :
        <div className="grammar-grid">{data.items.map((point, index) => <Link key={point.id} className="grammar-card card" to={`/grammars/${point.id}?${context}`}>
          <div className="grammar-card-meta"><span className="grammar-level-badge">N{point.jlptLevel}</span><span>{String((page - 1) * 20 + index + 1).padStart(2, '0')}</span></div>
          <h3 lang="ja">{point.title}</h3><p>{point.shortExplanation}</p>
          <div className="grammar-card-bottom"><span>{point.exampleCount} {t("ví dụ")}</span><span aria-hidden="true">{t("Khám phá bài học ↗")}</span></div>
        </Link>)}</div>}
      <nav className="grammar-pagination" aria-label={t("Phân trang ngữ pháp")}>
        <ActionButton icon="back" disabled={page <= 1} onClick={() => setParams(url(level, page - 1))}>{t("← Trước")}</ActionButton>
        <span>{t("Trang")} {page} / {Math.max(1, data.totalPages)}</span>
        <ActionButton icon="next" disabled={page >= data.totalPages} onClick={() => setParams(url(level, page + 1))}>{t("Tiếp →")}</ActionButton>
      </nav>
    </>}
    <Attribution />
  </main>
}

export function GrammarDetailPage() {
  useUiLanguage();

  const { id = '' } = useParams()
  const location = useLocation()
  const [retry, setRetry] = useState(0)
  const key = `${id}:${retry}`
  const [result, setResult] = useState<{ key: string; data?: GrammarDetail; error?: string }>({ key: '' })
  const [showRomaji, setShowRomaji] = useState(false)
  useEffect(() => {
    const controller = new AbortController()
    const request = /^[1-9]\d*$/.test(id) ? grammarDetail(id, controller.signal) : Promise.reject(new Error(t('Không tìm thấy bài ngữ pháp này.')))
    void request.then(data => { if (!controller.signal.aborted) setResult({ key, data }) })
      .catch(error => { if (!controller.signal.aborted) setResult({ key, error: error instanceof Error ? error.message : t('Không tải được bài học.') }) })
    return () => controller.abort()
  }, [id, key])
  const loading = result.key !== key
  const data = !loading ? result.data : undefined
  const back = `/grammars${location.search || `?level=${data?.jlptLevel ?? 5}`}`
  return <main id="main-content" className="container grammar-page grammar-detail" tabIndex={-1}>
    <ActionLink icon="back" className="grammar-back" to={back}>{t("← Danh sách ngữ pháp")}</ActionLink>
    {loading && <LoadingSpinner className="grammar-loading-indicator" label={t("Đang tải bài ngữ pháp…")} />}
    {!loading && result.error && <div className="grammar-feedback" role="alert"><p>{t(result.error)}</p><ActionButton icon="retry" onClick={() => setRetry(r => r + 1)}>{t("Thử lại")}</ActionButton></div>}
    {data && <article className="grammar-article">
      <header className="grammar-article-heading"><span className="grammar-level-badge">JLPT N{data.jlptLevel}</span>
        <h1 lang="ja">{data.title}</h1><p>{data.shortExplanation}</p><FlashcardButton draft={{front:data.title,back:data.longExplanation||data.shortExplanation,example:data.examples[0]?.japanese??'',notes:t("Cấu trúc: {0}", [data.formation]),sourceKind:'grammar',sourceId:String(data.id),sourceLabel:data.title}}>{t("＋ Thêm flashcard")}</FlashcardButton></header>
      <section><h2>{t("Cấu trúc")}</h2><div className="grammar-formation">{data.formation}</div></section>
      <section><h2>{t("Giải thích")}</h2><p className="grammar-explanation">{data.longExplanation}</p></section>
      <section><div className="grammar-example-heading"><h2>{t("Ví dụ")} <span>({data.examples.length})</span></h2>
        <ActionButton icon={showRomaji?'eyeOff':'eye'} type="button" aria-pressed={showRomaji} onClick={() => setShowRomaji(value => !value)}>{showRomaji ? t('Ẩn romaji') : t('Hiện romaji')}</ActionButton></div>
        <ol className="grammar-examples">{data.examples.map((example, index) => <li key={example.id}>
          <span className="grammar-example-number">{String(index + 1).padStart(2, '0')}</span><div>
            <p className="grammar-japanese" lang="ja">{example.japanese}</p>
            {showRomaji && example.romaji && <p className="grammar-romaji">{example.romaji}</p>}
            <p className="grammar-english" lang="en">{example.englishTranslation}</p><FlashcardButton draft={{front:example.japanese,back:example.englishTranslation,reading:example.romaji,notes:data.title,sourceKind:'grammar',sourceId:String(data.id),sourceLabel:data.title}}>{t("＋ Lưu câu vào flashcard")}</FlashcardButton>
          </div></li>)}</ol>
      </section>
      <Attribution sourceName={data.sourceName} sourceUrl={data.sourceUrl} />
    </article>}
  </main>
}
