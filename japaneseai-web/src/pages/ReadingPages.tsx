import FilterSelect from '../components/FilterSelect'
import ActionButton, { ActionLink } from '../components/ActionButton'
import ReadingPersonalTools from '../components/ReadingPersonalTools'
import { translate as t, useUiLanguage } from '../i18n/language'
import ReadingLookup from '../components/ReadingLookup'
import { SkeletonCardGrid, SkeletonDetail } from '../components/LoadingSkeleton'
import { useEffect, useState, type CSSProperties } from 'react'
import { Link, useLocation, useParams, useSearchParams } from 'react-router-dom'
import { DEFAULT_READING_SOURCE, READING_SOURCE_OPTIONS, readingDetail, readingImageUrl, readingSources, searchReadings, type ReadingBlock, type ReadingDetail, type ReadingMedia, type ReadingPage, type ReadingRun, type ReadingSource } from '../api/readingApi'
import './ReadingPages.css'

function safeLink(url: string) { return url.startsWith('https://') ? url : undefined }
function ExternalLink({ url, children }: { url: string; children: React.ReactNode }) {
  useUiLanguage();

  return <a href={safeLink(url)} target="_blank" rel="noreferrer">{children}</a>
}
function LocalImage({ id, thumbnail = false, alt, width, height }: { id: number; thumbnail?: boolean; alt: string; width?: number; height?: number }) {
  useUiLanguage();

  const [failed, setFailed] = useState(false)
  return failed ? <span className="reading-image-missing">{t("Ảnh không khả dụng")}</span> :
    <img src={readingImageUrl(id, thumbnail)} alt={alt} width={width} height={height} loading="lazy" decoding="async" onError={() => setFailed(true)} />
}
function SearchForm({ query, submit }: { query: string; submit: (query: string) => void }) {
  useUiLanguage();

  const [value, setValue] = useState(query)
  return <form className="reading-search" role="search" onSubmit={event => { event.preventDefault(); submit(value.trim()) }}>
    <label htmlFor="reading-query">{t("Tìm bài đọc hoặc tác giả")}</label><div>
      <input id="reading-query" type="search" maxLength={100} value={value} onChange={e => setValue(e.target.value)} placeholder={t("Tên bài hoặc tên tác giả bằng tiếng Nhật…")} />
      <ActionButton icon="search" variant="primary" type="submit">{t("Tìm kiếm")}</ActionButton></div>
  </form>
}

export function ReadingListPage() {
  useUiLanguage();

  const [params, setParams] = useSearchParams()
  const source = ['aozora', 'digital-agency', 'wikipedia'].includes(params.get('source') ?? '') ? params.get('source')! : DEFAULT_READING_SOURCE
  const length = ['short', 'medium', 'long'].includes(params.get('length') ?? '') ? params.get('length')! : ''
  const query = (params.get('q') ?? '').slice(0, 100)
  const rawPage = Number(params.get('page') ?? 1)
  const page = Number.isInteger(rawPage) && rawPage >= 1 && rawPage <= 100000 ? rawPage : 1
  const [retry, setRetry] = useState(0)
  const key = JSON.stringify([source, length, query, page, retry])
  const [result, setResult] = useState<{ key: string; sources?: ReadingSource[]; data?: ReadingPage; error?: string }>({ key: '' })
  useEffect(() => {
    const controller = new AbortController()
    const search = new URLSearchParams({ source, length, q: query, page: String(page), pageSize: '20' })
    void Promise.all([readingSources(controller.signal), searchReadings(search, controller.signal)])
      .then(([sources, data]) => { if (!controller.signal.aborted) setResult({ key, sources, data }) })
      .catch(error => { if (!controller.signal.aborted) setResult({ key, error: error instanceof Error ? error.message : t('Không tải được bài đọc.') }) })
    return () => controller.abort()
  }, [source, length, query, page, key])
  const loading = key !== result.key
  const data = loading ? undefined : result.data
  function url(next: { source?: string; length?: string; query?: string; page?: number }) {
    const p = new URLSearchParams({ page: String(next.page ?? 1) })
    if (next.source ?? source) p.set('source', next.source ?? source)
    if (next.length ?? length) p.set('length', next.length ?? length)
    if (next.query ?? query) p.set('q', next.query ?? query)
    return p
  }
  return <main id="main-content" className="container reading-page" tabIndex={-1} aria-busy={loading}>
    <header className="reading-intro"><span className="reading-eyebrow">{t("ĐỌC TIẾNG NHẬT MỖI NGÀY")}</span>
      <h1>{t("Readings")}<span>{t("Practice")}</span></h1><p>{t("Khám phá văn học, đời sống và kiến thức qua những bài đọc nguyên bản.")}</p></header>
    <nav className="reading-source-tabs" aria-label={t("Nguồn bài đọc")}>
      {READING_SOURCE_OPTIONS.map(s =>
        <Link key={s.key} to={`?${url({ source: s.key })}`} aria-current={s.key === source ? 'page' : undefined}>{s.name}<span>{result.sources?.find(item => item.key === s.key)?.count ?? '—'}</span></Link>)}
    </nav>
    <div className="reading-filter-row"><SearchForm key={`${query}:${source}:${length}:${page}`} query={query} submit={q => setParams(url({ query: q }))} />
      <label className="reading-length"><span>{t("Độ dài")}</span><FilterSelect value={length} onChange={e => setParams(url({ length: e.target.value }))}>
        <option value="">{t("Không giới hạn độ dài")}</option><option value="short">{t("Ngắn · dưới 2.000 ký tự")}</option>
        <option value="medium">{t("Vừa · 2.000–5.999 ký tự")}</option><option value="long">{t("Dài · từ 6.000 ký tự")}</option>
      </FilterSelect></label></div>
    {loading && <SkeletonCardGrid columns={3} count={6} hasMedia label={t("Đang tải bài đọc…")} />}
    {!loading && result.error && <div role="alert" className="reading-status"><p>{t(result.error)}</p><ActionButton icon="retry" variant="primary" onClick={() => setRetry(r => r + 1)}>{t("Thử lại")}</ActionButton></div>}
    {data && <><div className="reading-results-heading"><h2>{t("Thư viện bài đọc")}</h2><span>{data.totalCount} {t("bài · Tiếng Nhật nguyên bản")}</span></div>
      {!data.items.length && <p className="reading-status">{t("Chưa có bài phù hợp. Hãy thử nguồn hoặc từ khóa khác.")}</p>}
      <div className="reading-grid">{data.items.map(a => <Link key={a.id} className={`reading-card card${a.coverMediaId ? ' has-image' : ''}`} to={`/readings/${a.id}?${url({ page })}`}>
        {a.coverMediaId && <div className="reading-cover"><LocalImage key={a.coverMediaId} id={a.coverMediaId} thumbnail alt="" /></div>}
        <div className="reading-card-body">{a.coverMediaId && a.coverAuthor && <p className="reading-cover-credit" title={`${a.coverAuthor} · ${a.coverLicense}`}>{a.coverAuthor} · {a.coverLicense}</p>}<span className={`reading-source-label source-${a.source}`}>{a.sourceName}</span>
          <h3 lang="ja">{a.title}</h3><p className="reading-card-author">{a.author}</p><p className="reading-card-summary" lang="ja">{a.summary}</p>
          <div className="reading-card-meta"><span>{a.topic}</span><span>{a.characterCount.toLocaleString('vi-VN')} {t("ký tự ↗")}</span></div>
        </div></Link>)}</div>
      <nav className="reading-pagination" aria-label={t("Phân trang bài đọc")}><ActionButton icon="back" disabled={page <= 1} onClick={() => setParams(url({ page: page - 1 }))}>{t("Trước")}</ActionButton>
        <span>{t("Trang")} {page} / {Math.max(1, data.totalPages)}</span><ActionButton icon="next" disabled={page >= data.totalPages} onClick={() => setParams(url({ page: page + 1 }))}>{t("Tiếp")}</ActionButton></nav>
    </>}
    <p className="reading-library-note">{t("Nội dung từ Aozora Bunko, Digital Agency và Japanese Wikipedia. Thông tin nguồn và giấy phép có trong từng bài.")}</p>
  </main>
}

function Inline({ runs }: { runs: ReadingRun[] }) {
  useUiLanguage();

  return <>{runs.map((run, i) => run.reading ? <ruby key={i} title={run.readingOrigin === 'local' ? t('Furigana tự động') : undefined}>{run.text}<rp>（</rp><rt>{run.reading}</rt><rp>）</rp></ruby> : <span key={i}>{run.text}</span>)}</>
}
function Block({ block, media }: { block: ReadingBlock; media: ReadingMedia[] }) {
  useUiLanguage();

  if (block.kind === 'paragraph') return <p><Inline runs={block.runs} /></p>
  if (block.kind === 'list') {
    const Tag = block.ordered ? 'ol' : 'ul'
    return <Tag>{block.items.map((item, i) => <li key={i}><Inline runs={item} /></li>)}</Tag>
  }
  if (block.kind === 'table') return <div className="reading-table"><table><tbody>{block.rows.map((row, i) => <tr key={i}>{row.map((cell, j) => <td key={j}><Inline runs={cell} /></td>)}</tr>)}</tbody></table></div>
  if (block.kind === 'image') {
    const image = media.find(m => m.key === block.mediaKey && m.status === 'Downloaded')
    if (!image) return null
    return <figure className="reading-figure"><LocalImage key={image.id} id={image.id} alt={image.altText} width={image.width} height={image.height} />
      <figcaption>{image.caption && <span lang="ja">{image.caption}</span>}<span className="reading-image-credit">
        <ExternalLink url={image.descriptionUrl}>{image.author}</ExternalLink>{' · '}<ExternalLink url={image.licenseUrl}>{image.license}</ExternalLink>
      </span></figcaption></figure>
  }
  return null
}

export function ReadingDetailPage() {
  useUiLanguage();

  const { id = '' } = useParams()
  const location = useLocation()
  const [retry, setRetry] = useState(0)
  const key = `${id}:${retry}`
  const [result, setResult] = useState<{ key: string; data?: ReadingDetail; error?: string }>({ key: '' })
  const [size, setSize] = useState(20)
  const [ruby, setRuby] = useState(true)
  const validId = /^[1-9]\d*$/.test(id)
  const numericId = validId ? Number(id) : 0
  useEffect(() => {
    const controller = new AbortController()
    const request = validId ? readingDetail(id, controller.signal) : Promise.reject(new Error(t('Không tìm thấy bài đọc này.')))
    void request.then(data => { if (!controller.signal.aborted) setResult({ key, data }) })
      .catch(error => { if (!controller.signal.aborted) setResult({ key, error: error instanceof Error ? error.message : t('Không tải được bài đọc.') }) })
    return () => controller.abort()
  }, [id, validId, key])
  const loading = key !== result.key
  const data = loading ? undefined : result.data
  const backParams = new URLSearchParams(location.search)
  if (!READING_SOURCE_OPTIONS.some(s => s.key === backParams.get('source'))) backParams.set('source', data?.source ?? DEFAULT_READING_SOURCE)
  return <main id="main-content" className="container reading-page reading-detail" tabIndex={-1} aria-busy={loading}>
    <ActionLink icon="back" className="reading-back" to={`/readings?${backParams}`}>{t("Thư viện bài đọc")}</ActionLink>
    {!loading && result.error && <div role="alert" className="reading-status"><p>{t(result.error)}</p><ActionButton icon="retry" variant="primary" onClick={() => setRetry(r => r + 1)}>{t("Thử lại")}</ActionButton></div>}
    {validId && !result.error && <ReadingPersonalTools key={id} articleId={numericId} article={data} resume={new URLSearchParams(location.search).get("resume") === "1"} />}
    {loading && <SkeletonDetail label={t("Đang tải bài đọc…")} />}
    {data && <><header className="reading-detail-heading"><span className={`reading-source-label source-${data.source}`}>{data.sourceName}</span>
      <h1 lang="ja">{data.title}</h1><p>{data.author} <span>· {data.characterCount.toLocaleString('vi-VN')} {t("ký tự ·")} {data.topic}</span></p>
      <ExternalLink url={data.sourceUrl}>{t("Mở bài gốc ↗")}</ExternalLink></header>
      <div className="reading-tools"><div className="reading-type-controls"><span>{t("Cỡ chữ")}</span><button type="button" aria-label={t("Giảm cỡ chữ")} disabled={size <= 16} onClick={() => setSize(s => s - 2)}>A−</button>
        <span>{size}</span><button type="button" aria-label={t("Tăng cỡ chữ")} disabled={size >= 28} onClick={() => setSize(s => s + 2)}>A+</button>
        <ActionButton icon={ruby?'eyeOff':'eye'} aria-pressed={ruby} onClick={() => setRuby(r => !r)}>{ruby ? t('Ẩn furigana') : t('Hiện furigana')}</ActionButton></div>
      </div>
      {data.sections.some(s => s.blocks.some(b => {
        if (b.kind === 'paragraph') return b.runs.some(r => r.readingOrigin === 'local')
        if (b.kind === 'list') return b.items.some(item => item.some(r => r.readingOrigin === 'local'))
        if (b.kind === 'table') return b.rows.some(row => row.some(cell => cell.some(r => r.readingOrigin === 'local')))
        return false
      })) && <p className="reading-furigana-note">{t("Furigana bổ sung được tạo tự động bằng từ điển local; tên riêng và từ khó có thể đọc chưa chính xác. Furigana gốc được giữ nguyên.")}</p>}
      {data.sections.some(s => s.heading) && <details className="reading-toc"><summary>{t("Mục lục bài đọc")}</summary><ol>{data.sections.filter(s => s.heading).map(s => <li key={s.id}><a href={`#section-${s.id}`} lang="ja">{s.heading}</a></li>)}</ol></details>}
      <ReadingLookup key={id} articleId={data.id} articleTitle={data.title}><article className={`reading-content${ruby ? '' : ' hide-ruby'}`} lang="ja" style={{ '--reading-font-size': `${size}px` } as CSSProperties}>
        {data.sections.map(section => <section id={`section-${section.id}`} key={section.id}>
          {section.heading && <h2>{section.heading}</h2>}{section.blocks.map((block, i) => <div key={i} data-reading-block data-section={section.id} data-block={i}><Block block={block} media={data.media} /></div>)}
        </section>)}
      </article></ReadingLookup>
      <footer className="reading-attribution"><h2>{t("Nguồn và giấy phép")}</h2><p>{data.attribution}</p>
        <p><ExternalLink url={data.sourceUrl}>{data.sourceName} {t("· Bài gốc")}</ExternalLink>{' · '}<ExternalLink url={data.licenseUrl}>{data.license}</ExternalLink></p>
        {data.credits && <details><summary>{t("Thông tin xuất xứ")}</summary><p className="reading-credits">{data.credits}</p></details>}
        {data.media.some(m => m.status !== 'Downloaded') && <p>{t("Một số hình từ nguồn chưa được nhập do định dạng, giới hạn tải hoặc thông tin quyền sử dụng. Bạn có thể xem tại bài gốc.")}</p>}
      </footer>
    </>}
  </main>
}
