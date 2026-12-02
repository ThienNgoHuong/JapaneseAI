import ReadingLookup from '../components/ReadingLookup'
import LoadingSpinner from '../components/LoadingSpinner'
import { useEffect, useState, type CSSProperties } from 'react'
import { Link, useLocation, useParams, useSearchParams } from 'react-router-dom'
import { DEFAULT_READING_SOURCE, READING_SOURCE_OPTIONS, readingDetail, readingImageUrl, readingSources, searchReadings, type ReadingBlock, type ReadingDetail, type ReadingMedia, type ReadingPage, type ReadingRun, type ReadingSource } from '../api/readingApi'
import './ReadingPages.css'

function safeLink(url: string) { return url.startsWith('https://') ? url : undefined }
function ExternalLink({ url, children }: { url: string; children: React.ReactNode }) {
  return <a href={safeLink(url)} target="_blank" rel="noreferrer">{children}</a>
}
function LocalImage({ id, thumbnail = false, alt, width, height }: { id: number; thumbnail?: boolean; alt: string; width?: number; height?: number }) {
  const [failed, setFailed] = useState(false)
  return failed ? <span className="reading-image-missing">Ảnh không khả dụng</span> :
    <img src={readingImageUrl(id, thumbnail)} alt={alt} width={width} height={height} loading="lazy" decoding="async" onError={() => setFailed(true)} />
}
function SearchForm({ query, submit }: { query: string; submit: (query: string) => void }) {
  const [value, setValue] = useState(query)
  return <form className="reading-search" role="search" onSubmit={event => { event.preventDefault(); submit(value.trim()) }}>
    <label htmlFor="reading-query">Tìm bài đọc hoặc tác giả</label><div>
      <input id="reading-query" type="search" maxLength={100} value={value} onChange={e => setValue(e.target.value)} placeholder="Tên bài hoặc tên tác giả bằng tiếng Nhật…" />
      <button type="submit">Tìm kiếm</button></div>
  </form>
}

export function ReadingListPage() {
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
      .catch(error => { if (!controller.signal.aborted) setResult({ key, error: error instanceof Error ? error.message : 'Không tải được bài đọc.' }) })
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
  return <main id="main-content" className="container reading-page" tabIndex={-1}>
    <header className="reading-intro"><span className="reading-eyebrow">ĐỌC TIẾNG NHẬT MỖI NGÀY</span>
      <h1>Readings<span>Practice</span></h1><p>Khám phá văn học, đời sống và kiến thức qua những bài đọc nguyên bản.</p></header>
    <nav className="reading-source-tabs" aria-label="Nguồn bài đọc">
      {READING_SOURCE_OPTIONS.map(s =>
        <Link key={s.key} to={`?${url({ source: s.key })}`} aria-current={s.key === source ? 'page' : undefined}>{s.name}<span>{result.sources?.find(item => item.key === s.key)?.count ?? '—'}</span></Link>)}
    </nav>
    <div className="reading-filter-row"><SearchForm key={`${query}:${source}:${length}:${page}`} query={query} submit={q => setParams(url({ query: q }))} />
      <label className="reading-length">Độ dài<select value={length} onChange={e => setParams(url({ length: e.target.value }))}>
        <option value="">Không giới hạn độ dài</option><option value="short">Ngắn · dưới 2.000 ký tự</option>
        <option value="medium">Vừa · 2.000–5.999 ký tự</option><option value="long">Dài · từ 6.000 ký tự</option>
      </select></label></div>
    {loading && <LoadingSpinner className="reading-loading" label="Đang tải bài đọc…" />}
    {!loading && result.error && <div role="alert" className="reading-status"><p>{result.error}</p><button onClick={() => setRetry(r => r + 1)}>Thử lại</button></div>}
    {data && <><div className="reading-results-heading"><h2>Thư viện bài đọc</h2><span>{data.totalCount} bài · Tiếng Nhật nguyên bản</span></div>
      {!data.items.length && <p className="reading-status">Chưa có bài phù hợp. Hãy thử nguồn hoặc từ khóa khác.</p>}
      <div className="reading-grid">{data.items.map(a => <Link key={a.id} className={`reading-card card${a.coverMediaId ? ' has-image' : ''}`} to={`/readings/${a.id}?${url({ page })}`}>
        {a.coverMediaId && <div className="reading-cover"><LocalImage key={a.coverMediaId} id={a.coverMediaId} thumbnail alt="" /></div>}
        <div className="reading-card-body">{a.coverMediaId && a.coverAuthor && <p className="reading-cover-credit" title={`${a.coverAuthor} · ${a.coverLicense}`}>{a.coverAuthor} · {a.coverLicense}</p>}<span className={`reading-source-label source-${a.source}`}>{a.sourceName}</span>
          <h3 lang="ja">{a.title}</h3><p className="reading-card-author">{a.author}</p><p className="reading-card-summary" lang="ja">{a.summary}</p>
          <div className="reading-card-meta"><span>{a.topic}</span><span>{a.characterCount.toLocaleString('vi-VN')} ký tự ↗</span></div>
        </div></Link>)}</div>
      <nav className="reading-pagination" aria-label="Phân trang bài đọc"><button disabled={page <= 1} onClick={() => setParams(url({ page: page - 1 }))}>← Trước</button>
        <span>Trang {page} / {Math.max(1, data.totalPages)}</span><button disabled={page >= data.totalPages} onClick={() => setParams(url({ page: page + 1 }))}>Tiếp →</button></nav>
    </>}
    <p className="reading-library-note">Nội dung từ Aozora Bunko, Digital Agency và Japanese Wikipedia. Thông tin nguồn và giấy phép có trong từng bài.</p>
  </main>
}

function Inline({ runs }: { runs: ReadingRun[] }) {
  return <>{runs.map((run, i) => run.reading ? <ruby key={i} title={run.readingOrigin === 'local' ? 'Furigana tự động' : undefined}>{run.text}<rp>（</rp><rt>{run.reading}</rt><rp>）</rp></ruby> : <span key={i}>{run.text}</span>)}</>
}
function Block({ block, media }: { block: ReadingBlock; media: ReadingMedia[] }) {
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
  const { id = '' } = useParams()
  const location = useLocation()
  const [retry, setRetry] = useState(0)
  const key = `${id}:${retry}`
  const [result, setResult] = useState<{ key: string; data?: ReadingDetail; error?: string }>({ key: '' })
  const [size, setSize] = useState(20)
  const [ruby, setRuby] = useState(true)
  useEffect(() => {
    const controller = new AbortController()
    const request = /^[1-9]\d*$/.test(id) ? readingDetail(id, controller.signal) : Promise.reject(new Error('Không tìm thấy bài đọc này.'))
    void request.then(data => { if (!controller.signal.aborted) setResult({ key, data }) })
      .catch(error => { if (!controller.signal.aborted) setResult({ key, error: error instanceof Error ? error.message : 'Không tải được bài đọc.' }) })
    return () => controller.abort()
  }, [id, key])
  const loading = key !== result.key
  const data = loading ? undefined : result.data
  const backParams = new URLSearchParams(location.search)
  if (!READING_SOURCE_OPTIONS.some(s => s.key === backParams.get('source'))) backParams.set('source', data?.source ?? DEFAULT_READING_SOURCE)
  return <main id="main-content" className="container reading-page reading-detail" tabIndex={-1}>
    <Link className="reading-back" to={`/readings?${backParams}`}>← Thư viện bài đọc</Link>
    {loading && <LoadingSpinner className="reading-loading" label="Đang tải bài đọc…" />}
    {!loading && result.error && <div role="alert" className="reading-status"><p>{result.error}</p><button onClick={() => setRetry(r => r + 1)}>Thử lại</button></div>}
    {data && <><header className="reading-detail-heading"><span className={`reading-source-label source-${data.source}`}>{data.sourceName}</span>
      <h1 lang="ja">{data.title}</h1><p>{data.author} <span>· {data.characterCount.toLocaleString('vi-VN')} ký tự · {data.topic}</span></p>
      <ExternalLink url={data.sourceUrl}>Mở bài gốc ↗</ExternalLink></header>
      <div className="reading-tools"><div className="reading-type-controls"><span>Cỡ chữ</span><button aria-label="Giảm cỡ chữ" disabled={size <= 16} onClick={() => setSize(s => s - 2)}>A−</button>
        <span>{size}</span><button aria-label="Tăng cỡ chữ" disabled={size >= 28} onClick={() => setSize(s => s + 2)}>A+</button>
        <button aria-pressed={ruby} onClick={() => setRuby(r => !r)}>{ruby ? 'Ẩn furigana' : 'Hiện furigana'}</button></div>
      </div>
      {data.sections.some(s => s.blocks.some(b => {
        if (b.kind === 'paragraph') return b.runs.some(r => r.readingOrigin === 'local')
        if (b.kind === 'list') return b.items.some(item => item.some(r => r.readingOrigin === 'local'))
        if (b.kind === 'table') return b.rows.some(row => row.some(cell => cell.some(r => r.readingOrigin === 'local')))
        return false
      })) && <p className="reading-furigana-note">Furigana bổ sung được tạo tự động bằng từ điển local; tên riêng và từ khó có thể đọc chưa chính xác. Furigana gốc được giữ nguyên.</p>}
      {data.sections.some(s => s.heading) && <details className="reading-toc"><summary>Mục lục bài đọc</summary><ol>{data.sections.filter(s => s.heading).map(s => <li key={s.id}><a href={`#section-${s.id}`} lang="ja">{s.heading}</a></li>)}</ol></details>}
      <ReadingLookup key={id} articleId={data.id} articleTitle={data.title}><article className={`reading-content${ruby ? '' : ' hide-ruby'}`} lang="ja" style={{ '--reading-font-size': `${size}px` } as CSSProperties}>
        {data.sections.map(section => <section id={`section-${section.id}`} key={section.id}>
          {section.heading && <h2>{section.heading}</h2>}{section.blocks.map((block, i) => <Block key={i} block={block} media={data.media} />)}
        </section>)}
      </article></ReadingLookup>
      <footer className="reading-attribution"><h2>Nguồn và giấy phép</h2><p>{data.attribution}</p>
        <p><ExternalLink url={data.sourceUrl}>{data.sourceName} · Bài gốc</ExternalLink>{' · '}<ExternalLink url={data.licenseUrl}>{data.license}</ExternalLink></p>
        {data.credits && <details><summary>Thông tin xuất xứ</summary><p className="reading-credits">{data.credits}</p></details>}
        {data.media.some(m => m.status !== 'Downloaded') && <p>Một số hình từ nguồn chưa được nhập do định dạng, giới hạn tải hoặc thông tin quyền sử dụng. Bạn có thể xem tại bài gốc.</p>}
      </footer>
    </>}
  </main>
}
