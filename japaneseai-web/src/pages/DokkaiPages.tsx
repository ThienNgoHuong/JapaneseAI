import { useCallback, useEffect, useRef, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { learningRequest as api } from '../api/learningApi'
import { translate as t, useUiLanguage } from '../i18n/language'
import ActionButton, { ActionLink } from '../components/ActionButton'
import ActionIcon from '../components/ActionIcon'
import FilterSelect from '../components/FilterSelect'
import FlashcardModal from '../components/FlashcardModal'
import { SkeletonCardGrid, SkeletonDashboard, SkeletonDetail, SkeletonTable } from '../components/LoadingSkeleton'
import './DokkaiPages.css'

const base = 'jlpt-readings'
type Article = { id: string; title: string; level: number; kind: string; topic: string; hidden: boolean; status?: string; activeAttemptId?: string; answered?: number; total?: number; latestScore?: number | null; completedCount?: number; latestAttemptId?: string; characterCount?: number; targetLength?: number }
type Job = { id: string; level: number; kind: string; topic: string; status: string; calls: number; error: string; articleId?: string }
type Quota = { limit: number; used: number; reserved: number; resetsAt: string; exempt: boolean }
type Attempt = { id: string; articleId: string; title: string; passages: string[]; questions: { prompt: string; options: string[]; correct: number | null; explanationVi?: string; explanationEn?: string; evidence?: string }[]; answers: (number | null)[]; submitted: boolean; score: number | null; version: string }
type Report = { id: string; articleId: string; question?: number; reason: string; description: string; status: string }
type Usage = { jobId: string; model: string; status: string; inputTokens: number | null; outputTokens: number | null; thinkingTokens: number | null; durationMs: number; createdAt: string }
type Config = { enabled: boolean; paused: boolean; model: string; dailyLimit: number; concurrency: number; requestsPerMinute: number; capacity: number; timeoutSeconds: number; retries: number; lifetimeMinutes: number; version: string }
type GenerationPopup = { id?: string; articleId?: string; state: 'submitting' | 'generating' | 'cancelling' | 'success' | 'error'; message?: string }

const activeJob = (j: Job) => ['Queued', 'Running', 'Waiting'].includes(j.status)
const kinds = (n: number) => ['short', 'medium', ...([1, 3].includes(n) ? ['long'] : []), ...(n <= 2 ? ['thematic', 'integrated'] : [])]
function useText() { const language = useUiLanguage(); return (vi: string, en: string) => language === 'vi' ? vi : en }

export function readingParagraphs(text: string): string[] {
  const explicit = text.split(/\r?\n\s*\r?\n|\r?\n/).map(x => x.trim()).filter(Boolean)
  if (explicit.length > 1 || text.length < 300) return explicit
  // Display-only fallback for legacy single-block text; stored content stays unchanged.
  const sentences = text.match(/[^。！？]+[。！？]*[」』）]*/gu) ?? [text]
  const paragraphs: string[] = []
  let buffer = ''
  for (const sentence of sentences) {
    buffer += sentence
    if (buffer.length >= 150) { paragraphs.push(buffer); buffer = '' }
  }
  if (buffer) paragraphs.push(buffer)
  return paragraphs
}

const userSafeDokkaiErrors = new Set([
  'Daily generation limit reached.',
  'You already have an active generation.',
  'Generation is temporarily disabled.',
  'The generation queue is full. Try later.',
  'Enter a topic (1–200 characters) and operation ID.',
  'Generation expired. Quota released.',
  'Generation already finished. Refresh to see its result.',
  'Đã hủy tạo bài. Lượt được hoàn lại.',
  'Generation cancelled. Quota released.',
])

function formatDokkaiGenerationError(message: string | undefined, fallback: string) {
  if (message && userSafeDokkaiErrors.has(message)) return t(message)
  return fallback
}

function label(k: string, vi: boolean) {
  return ({ short: vi ? 'Đoản văn' : 'Short', medium: vi ? 'Trung văn' : 'Medium', long: vi ? 'Trường văn' : 'Long', thematic: vi ? 'Hiểu chủ đề' : 'Thematic', integrated: vi ? 'Đối chiếu hai văn bản' : 'Integrated' })[k] ?? k
}

export function DokkaiLibraryPage() {
  const tr = useText(), lang = useUiLanguage(), navigate = useNavigate()
  const [level, setLevel] = useState('3'), [kind, setKind] = useState('short'), [topic, setTopic] = useState(''), [topicChoice, setTopicChoice] = useState('')
  const [articles, setArticles] = useState<Article[]>([]), [jobs, setJobs] = useState<Job[]>([]), [quota, setQuota] = useState<Quota>()
  const [error, setError] = useState(''), [busy, setBusy] = useState(false), [loading, setLoading] = useState(true), [action, setAction] = useState('')
  const [generation, setGeneration] = useState<GenerationPopup>()
  const [libraryStatus, setLibraryStatus] = useState('all'), [libraryLevel, setLibraryLevel] = useState(''), [libraryKind, setLibraryKind] = useState('')
  const restoredQueue = useRef(false)
  const cancelRequested = useRef(false)
  const op = useRef(crypto.randomUUID())
  const requestSeq = useRef(0)
  const pollController = useRef<AbortController | null>(null)
  const mounted = useRef(true)

  const load = useCallback(async () => {
    pollController.current?.abort()
    const controller = new AbortController()
    pollController.current = controller
    const seq = ++requestSeq.current
    try {
      const [a, j, q] = await Promise.all([
        api<Article[]>(base, 'GET', undefined, controller.signal),
        api<Job[]>(base + '/jobs', 'GET', undefined, controller.signal),
        api<Quota>(base + '/quota', 'GET', undefined, controller.signal),
      ])
      if (!mounted.current || controller.signal.aborted || seq !== requestSeq.current) return
      setArticles(a); setJobs(j); setQuota(q); setError('')
    } catch (e) {
      if (!mounted.current || controller.signal.aborted || seq !== requestSeq.current) return
      setError((e as Error).message)
    } finally {
      if (mounted.current && seq === requestSeq.current) setLoading(false)
    }
  }, [])

  useEffect(() => {
    mounted.current = true
    void load()
    return () => { mounted.current = false; pollController.current?.abort() }
  }, [load])

  const hasActiveJobs = jobs.some(activeJob) || generation?.state === 'generating'

  // Only poll when there is at least one active generation job and the tab is visible.
  useEffect(() => {
    if (!hasActiveJobs) return
    const tick = () => {
      if (document.visibilityState === 'visible') void load()
    }
    const timer = setInterval(tick, 5000)
    document.addEventListener('visibilitychange', tick)
    return () => { clearInterval(timer); document.removeEventListener('visibilitychange', tick) }
  }, [hasActiveJobs, load])

  async function run(task: () => Promise<unknown>, name = 'other') {
    if (busy) return
    setAction(name); setBusy(true); setError('')
    try { await task(); await load() }
    catch (e) { setError((e as Error).message) }
    finally { setBusy(false); setAction('') }
  }

  async function cancelGeneration(id: string) {
    setGeneration({ id, state: 'cancelling' })
    try { await api(base + '/jobs/' + id + '/cancel', 'POST'); setGeneration(undefined); await load() }
    catch (e) {
      const latest = await api<Job[]>(base + '/jobs').catch(() => [])
      const job = latest.find(j => j.id === id)
      setGeneration(job?.status === 'Succeeded' ? { id, articleId: job.articleId, state: 'success' } : { id, state: 'error', message: (e as Error).message })
    }
  }

  function closeGeneration() {
    if (!generation) return
    if (generation.state === 'success' || generation.state === 'error') { setGeneration(undefined); return }
    if (generation.state === 'cancelling') return
    cancelRequested.current = true
    if (generation.id) void cancelGeneration(generation.id)
    else setGeneration({ state: 'cancelling' })
  }

  async function generate(retryJob?: Pick<Job, 'level' | 'kind' | 'topic'>) {
    if (busy) return
    cancelRequested.current = false
    setGeneration({ state: 'submitting' }); setBusy(true); setAction('generate'); setError('')
    try {
      const job = await api<Job>(base + '/jobs', 'POST', { operationId: op.current, level: retryJob?.level ?? +level, kind: retryJob?.kind ?? kind, topic: retryJob?.topic ?? topic.trim() })
      op.current = crypto.randomUUID()
      if (cancelRequested.current) await cancelGeneration(job.id)
      else setGeneration({ id: job.id, articleId: job.articleId, state: job.status === 'Succeeded' ? 'success' : 'generating' })
      await load()
    } catch (e) {
      op.current = crypto.randomUUID()
      setGeneration({ state: 'error', message: (e as Error).message })
    } finally { setBusy(false); setAction('') }
  }

  useEffect(() => {
    if (!generation?.id || generation.state !== 'generating') return
    const job = jobs.find(j => j.id === generation.id)
    if (job?.status === 'Succeeded') {
      setGeneration({ id: job.id, articleId: job.articleId, state: 'success' })
    } else if (job?.status === 'Failed') {
      setGeneration({ id: job.id, state: 'error', message: job.error || tr('OhlaNeko gặp chút trục trặc. Bạn thử lại nhé!', 'OhlaNeko hit a snag. Try again?') })
    } else if (job?.status === 'Cancelled') {
      setGeneration({ id: job.id, state: 'error', message: job.error || tr('Đã hủy tạo bài. Lượt được hoàn lại.', 'Generation cancelled. Quota released.') })
    }
  }, [jobs, generation?.id, generation?.state, tr])

  useEffect(() => {
    if (loading || restoredQueue.current) return
    restoredQueue.current = true
    const job = jobs.find(activeJob)
    if (job && !generation) setGeneration({ id: job.id, state: 'generating' })
  }, [loading, jobs, generation])

  const currentJob = jobs.find(j => j.id === generation?.id)
  const generatedArticleId = generation?.articleId ?? currentJob?.articleId
  const generationStage = generation?.state === 'submitting' ? tr('Đang gửi yêu cầu…', 'Submitting…') : generation?.state === 'cancelling' ? tr('Đang hủy…', 'Cancelling…') : currentJob?.status === 'Waiting' ? tr('Chờ thử lại', 'Waiting to retry') : currentJob?.status === 'Queued' ? tr('Đang chờ', 'Queued') : tr('Đang tạo bài…', 'Generating…')

  async function start(article?: string) {
    const query = article ? 'article=' + article : new URLSearchParams({ ...(level ? { level } : {}), ...(kind ? { kind } : {}), ...(topic.trim() ? { topic: topic.trim() } : {}) }).toString()
    const a = await api<Attempt>(base + '/start?' + query, 'POST')
    navigate('/readings/jlpt/attempts/' + a.id)
  }

  return (
    <main className="dokkai-page" id="main-content" aria-busy={loading}>
      <header>
        <span className="dokkai-eyebrow">読解 · JLPT PRACTICE</span>
        <h1>{tr('Luyện đọc JLPT', 'JLPT reading practice')}</h1>
        <p>{tr('Bài đọc AI theo cấp độ và chủ đề của bạn. Đây không phải đề thi chính thức.', 'AI reading practice for your level and interests. These are not official exam questions.')}</p>
      </header>
      {error && <p className="dokkai-error" role="alert">{t(error)}</p>}
      <section className="dokkai-panel">
        <h2>{tr('Hôm nay bạn muốn đọc gì?', 'What would you like to read?')}</h2>
        <div className="dokkai-filters">
          <label>
            {tr('Cấp độ', 'Level')}
            <FilterSelect value={level} onChange={e => { op.current = crypto.randomUUID(); setLevel(e.target.value); setKind('') }}>
              <option value="">{tr('Tất cả cấp độ', 'Any level')}</option>
              {[5, 4, 3, 2, 1].map(n => <option key={n} value={n}>N{n}</option>)}
            </FilterSelect>
          </label>
          <label>
            {tr('Dạng bài', 'Reading type')}
            <FilterSelect value={kind} onChange={e => { op.current = crypto.randomUUID(); setKind(e.target.value) }}>
              <option value="">{tr('Tất cả dạng', 'Any type')}</option>
              {(level ? kinds(+level) : ['short', 'medium', 'long', 'thematic', 'integrated']).map(k => <option key={k} value={k}>{label(k, lang === 'vi')}</option>)}
            </FilterSelect>
          </label>
          <label>
            {tr('Chủ đề (không bắt buộc khi random)', 'Topic (optional for random)')}
            <FilterSelect value={topicChoice} onChange={e => { op.current = crypto.randomUUID(); setTopicChoice(e.target.value); setTopic(e.target.value === 'custom' ? '' : e.target.value) }}>
              <option value="">{tr('Chủ đề ngẫu nhiên / Tất cả', 'Random topic / Any topic')}</option>
              {[['Daily life', 'Đời sống'], ['Travel', 'Du lịch'], ['Work', 'Công việc'], ['School', 'Trường học'], ['Culture', 'Văn hóa'], ['Environment', 'Môi trường']].map(([key, vi]) => <option key={key} value={key}>{tr(vi, key)}</option>)}
              <option value="custom">{tr('Tự nhập chủ đề…', 'Custom topic…')}</option>
            </FilterSelect>
            {topicChoice === 'custom' && <input aria-label={tr('Chủ đề tùy chọn', 'Custom topic')} placeholder={tr('Nhập chủ đề bạn muốn đọc', 'Enter your reading topic')} maxLength={200} value={topic} onChange={e => { op.current = crypto.randomUUID(); setTopic(e.target.value) }} />}
          </label>
        </div>
        <div className="dokkai-actions">
          <ActionButton icon="plus" variant="primary" pending={action === 'generate'} disabled={busy || !level || !kind || (!quota?.exempt && jobs.some(activeJob))} onClick={() => void generate()}>
            {action === 'generate' ? tr('Đang gửi yêu cầu…', 'Submitting…') : tr('Tạo bài AI', 'Generate with AI')}
          </ActionButton>
          <ActionButton icon="play" pending={action === 'random'} disabled={busy} onClick={() => void run(() => start(), 'random')}>
            {tr('Luyện bài ngẫu nhiên', 'Random practice')}
          </ActionButton>
        </div>
        {quota && (
          <p className="dokkai-muted">
            <strong className="dokkai-quota">{tr('Lượt còn lại', 'Remaining')}: {quota.exempt ? '∞' : Math.max(0, quota.limit - quota.used - quota.reserved)}</strong> · {quota.exempt ? tr('Admin: không giới hạn lượt/ngày.', 'Admin: no daily application limit.') : `${tr('Đã dùng', 'Used')}: ${quota.used}/${quota.limit} · ${tr('Đang giữ', 'Reserved')}: ${quota.reserved}`}{!quota.exempt && <> · {tr('Reset', 'Resets')}: {new Date(quota.resetsAt).toLocaleString(lang === 'vi' ? 'vi-VN' : 'en-GB')}</>}
          </p>
        )}
      </section>
      <section className="dokkai-library">
        <div className="dokkai-section-heading">
          <div>
            <span className="dokkai-eyebrow">読 · YOUR COLLECTION</span>
            <h2>{tr('Thư viện của tôi', 'My library')} · {articles.length}</h2>
          </div>
          <ActionLink icon="clock" to="/dashboard?tab=practice">{tr('Lịch sử trong Dashboard', 'History in Dashboard')}</ActionLink>
        </div>
        <div className="dokkai-filters dokkai-library-filters">
          <label>
            {tr('Trạng thái', 'Status')}
            <FilterSelect value={libraryStatus} onChange={e => setLibraryStatus(e.target.value)}>
              {[['all', 'Tất cả', 'All'], ['New', 'Chưa làm', 'Not started'], ['InProgress', 'Đang làm', 'In progress'], ['Completed', 'Đã làm', 'Completed']].map(([v, vi, en]) => <option key={v} value={v}>{tr(vi, en)}</option>)}
            </FilterSelect>
          </label>
          <label>
            JLPT
            <FilterSelect value={libraryLevel} onChange={e => setLibraryLevel(e.target.value)}>
              <option value="">{tr('Tất cả', 'All')}</option>
              {[5, 4, 3, 2, 1].map(n => <option key={n} value={n}>N{n}</option>)}
            </FilterSelect>
          </label>
          <label>
            {tr('Dạng bài', 'Reading type')}
            <FilterSelect value={libraryKind} onChange={e => setLibraryKind(e.target.value)}>
              <option value="">{tr('Tất cả', 'All')}</option>
              {['short', 'medium', 'long', 'thematic', 'integrated'].map(k => <option key={k} value={k}>{label(k, lang === 'vi')}</option>)}
            </FilterSelect>
          </label>
        </div>
        {loading ? (
          <SkeletonCardGrid columns={3} count={3} label={tr('Đang tải thư viện…', 'Loading library…')} />
        ) : (
          <>
            <div className="dokkai-grid">
              {articles.filter(a => (libraryStatus === 'all' || (a.status ?? 'New') === libraryStatus) && (!libraryLevel || a.level === +libraryLevel) && (!libraryKind || a.kind === libraryKind)).map(a => (
                <article className={'dokkai-panel dokkai-article-card status-' + (a.status ?? 'New')} key={a.id}>
                  <div className="dokkai-card-badges">
                    <span className="dokkai-level">N{a.level}</span>
                    <span className="dokkai-status-badge">{a.status === 'InProgress' ? tr('Đang làm', 'In progress') : a.status === 'Completed' ? tr('Đã làm', 'Completed') : tr('Chưa làm', 'Not started')}</span>
                  </div>
                  <span className="dokkai-card-kind">{label(a.kind, lang === 'vi')} · AI</span>
                  <h3 lang="ja">{a.title}</h3>
                  <p className="dokkai-topic">{a.topic}</p>
                  {a.status === 'InProgress' && (
                    <div className="dokkai-card-progress">
                      <progress max={a.total || 1} value={a.answered ?? 0} aria-label={tr('Tiến trình trả lời', 'Answer progress')} />
                      <small>{a.answered ?? 0}/{a.total ?? 0} {tr('câu đã trả lời', 'answered')}</small>
                    </div>
                  )}
                  {(a.completedCount ?? 0) > 0 && <p className="dokkai-card-result">{tr('Lần gần nhất', 'Latest')}: {a.latestScore}/{a.total} · {a.completedCount} {tr('lượt hoàn thành', 'completed attempts')}</p>}
                  <div className="dokkai-card-actions">
                    {a.activeAttemptId ? (
                      <ActionLink icon="play" variant="primary" to={'/readings/jlpt/attempts/' + a.activeAttemptId}>{tr('Tiếp tục', 'Continue')}</ActionLink>
                    ) : (
                      <ActionButton icon={a.status === 'Completed' ? 'retry' : 'book'} pending={action === a.id} disabled={busy} onClick={() => void run(() => start(a.id), a.id)}>
                        {a.status === 'Completed' ? tr('Làm lại', 'Try again') : tr('Bắt đầu', 'Start')}
                      </ActionButton>
                    )}
                    {a.latestAttemptId && <ActionLink icon="eye" to={'/readings/jlpt/attempts/' + a.latestAttemptId}>{tr('Kết quả', 'Results')}</ActionLink>}
                  </div>
                </article>
              ))}
            </div>
            {!articles.length && (
              <div className="dokkai-empty">
                <img src="/study-neko.svg" alt="OhlaNeko" width="110" />
                <p>{tr('Chưa có bài. Hãy tạo bài hoặc luyện random để bắt đầu.', 'No articles yet. Generate one or start random practice.')}</p>
              </div>
            )}
          </>
        )}
      </section>
      {generation && (
        <FlashcardModal
          title={generation.state === 'success' ? tr('Tạo bài thành công!', 'Your reading is ready!') : generation.state === 'error' ? tr('Chưa tạo được bài', 'Could not generate reading') : tr('Hàng chờ tạo bài', 'Generation queue')}
          busy={generation.state === 'cancelling' || (generation.state === 'success' && busy)}
          closeOnBackdrop={false}
          closeOnEscape={false}
          onClose={closeGeneration}
        >
          <div className={'dokkai-generation ' + (generation.state === 'success' ? 'is-success' : generation.state === 'error' ? 'is-error' : '')}>
            <svg className="dokkai-mascot" viewBox="0 0 240 180" role="img" aria-label={generation.state === 'error' ? tr('OhlaNeko đang buồn', 'Sad OhlaNeko') : tr('OhlaNeko đọc sách', 'OhlaNeko reading a book')}>
              <g className="dokkai-mascot-float">
                <path d="M57 83 48 25 91 51M149 51 192 25 184 83" fill="var(--soft)" stroke="var(--ink)" strokeWidth="3" />
                <ellipse cx="120" cy="83" rx="66" ry="51" fill="var(--surface)" stroke="var(--ink)" strokeWidth="3" />
                <path d={generation.state === 'error' ? 'M89 78q8 10 16 0m30 0q8 10 16 0m-36 22q5-7 10 0' : 'M89 82q8-10 16 0m30 0q8-10 16 0m-36 15q5 7 10 0'} fill="none" stroke="var(--ink)" strokeWidth="3" strokeLinecap="round" />
                <circle cx="78" cy="96" r="8" fill="var(--accent-soft)" />
                <circle cx="162" cy="96" r="8" fill="var(--accent-soft)" />
                <path d="M50 112q35-12 70 8 35-20 70-8v47q-35-12-70 8-35-20-70-8z" fill="var(--sage)" stroke="var(--ink)" strokeWidth="3" />
                <path d="M120 120v47m-58-41 42 9m-42 5 42 9m32-14 42-9m-42 23 42-9" stroke="var(--surface)" strokeWidth="2" />
                <text x="114" y="68" fill="var(--accent)" fontSize="19">あ</text>
              </g>
              {generation.state === 'error' && <path className="dokkai-teardrop" d="M159 86q-9 13 0 13t0-13" fill="var(--ink-soft)" />}
              <g className="dokkai-sparkles" fill="var(--accent)">
                <path d="m28 63 3 8 8 3-8 3-3 8-3-8-8-3 8-3zm180 33 3 8 8 3-8 3-3 8-3-8-8-3 8-3z" />
              </g>
            </svg>
            {generation.state !== 'error' && (
              <div className={'dokkai-generation-progress' + (generation.state === 'success' ? ' is-complete' : '')} role="progressbar" aria-label={tr('Tiến trình tạo bài', 'Generation progress')} aria-valuetext={generation.state === 'success' ? tr('Hoàn thành', 'Complete') : generationStage} {...(generation.state === 'success' ? { 'aria-valuenow': 100, 'aria-valuemin': 0, 'aria-valuemax': 100 } : {})}><span /></div>
            )}
            {generation.state === 'generating' && (
              <>
                <strong className="dokkai-generation-stage">{generationStage}</strong>
                {currentJob && <p className="dokkai-muted">N{currentJob.level} · {currentJob.topic}</p>}
                {jobs.filter(activeJob).length > 1 && (
                  <div className="dokkai-queue-items" aria-label={tr('Các bài đang tạo', 'Active generations')}>
                    {jobs.filter(activeJob).map(j => <ActionButton key={j.id} icon="book" aria-pressed={generation.id === j.id} onClick={() => setGeneration({ id: j.id, state: 'generating' })}>N{j.level} · {j.topic}</ActionButton>)}
                  </div>
                )}
              </>
            )}
            <div role="status" aria-live="polite">
              {generation.state === 'success' ? (
                <><h3>{tr('Bài đọc đã sẵn sàng!', 'Your reading is ready!')}</h3><p>{tr('Đã thêm vào thư viện của bạn.', 'Added to your library.')}</p></>
              ) : generation.state === 'error' ? (
                <p role="alert">{formatDokkaiGenerationError(generation.message, tr('OhlaNeko gặp chút trục trặc. Bạn thử lại nhé!', 'OhlaNeko hit a snag. Try again?'))}</p>
              ) : (
                <>
                  <p>{generation.state === 'cancelling' ? tr('Đang hủy, vui lòng chờ xác nhận…', 'Cancelling, please wait for confirmation…') : tr('OhlaNeko đang giúp bạn chuẩn bị bài đọc…', 'OhlaNeko is preparing your reading…')}</p>
                  <p className="dokkai-muted">{tr('Hủy trước khi lưu: không mất lượt.', 'Cancel before saving: no generation used.')}</p>
                </>
              )}
            </div>
            <p className="dokkai-quota">{tr('Lượt còn lại', 'Remaining')}: {quota?.exempt ? '∞' : quota ? Math.max(0, quota.limit - quota.used - quota.reserved) : '—'}</p>
            {generation.state === 'success' && error && <p className="dokkai-error" role="alert">{t(error)}</p>}
            <div className="dokkai-actions dokkai-generation-actions">
              {generation.state === 'success' && (
                <ActionButton icon="play" variant="primary" pending={busy && action === 'start-generated'} disabled={busy || !generatedArticleId} onClick={() => { if (generatedArticleId) void run(() => start(generatedArticleId), 'start-generated') }}>
                  {tr('Làm bài ngay', 'Start reading now')}
                </ActionButton>
              )}
              {generation.state === 'error' && (
                <ActionButton icon="retry" variant="primary" disabled={busy || (!quota?.exempt && jobs.some(activeJob))} onClick={() => void generate(currentJob)}>
                  {tr('Thử lại', 'Try again')}
                </ActionButton>
              )}
              <ActionButton icon={generation.state === 'success' ? 'check' : 'close'} disabled={generation.state === 'cancelling' || busy} onClick={closeGeneration}>
                {generation.state === 'success' || generation.state === 'error' ? tr('Đóng', 'Close') : tr('Hủy tạo bài', 'Cancel generation')}
              </ActionButton>
            </div>
          </div>
        </FlashcardModal>
      )}
    </main>
  )
}

export function DokkaiAttemptPage() {
  const { id } = useParams(), tr = useText(), lang = useUiLanguage()
  const [data, setData] = useState<Attempt>(), [answers, setAnswers] = useState<(number | null)[]>([]), [error, setError] = useState('')
  const [savingState, setSavingState] = useState<'' | 'auto' | 'manual' | 'submit'>('')
  const [report, setReport] = useState<number | null | undefined>(), [reason, setReason] = useState('answer'), [description, setDescription] = useState(''), [reportBusy, setReportBusy] = useState(false), [reportError, setReportError] = useState('')
  const [notice, setNotice] = useState('')
  const revision = useRef(''), saving = useRef(false), dirty = useRef(false), latestAnswers = useRef<(number | null)[]>([])
  const submittedRef = useRef(false)
  latestAnswers.current = answers
  submittedRef.current = Boolean(data?.submitted)

  useEffect(() => {
    const controller = new AbortController()
    setData(undefined); setAnswers([]); setError(''); setNotice(''); dirty.current = false; revision.current = ''
    void api<Attempt>(base + '/attempts/' + id, 'GET', undefined, controller.signal)
      .then(a => {
        if (!controller.signal.aborted) { setData(a); setAnswers(a.answers); revision.current = a.version }
      })
      .catch(e => {
        if (!controller.signal.aborted) setError((e as Error).message)
      })
    return () => {
      controller.abort()
      if (dirty.current && !submittedRef.current && revision.current && id) {
        dirty.current = false
        void api<Attempt>(base + '/attempts/' + id + '/answers', 'POST', { version: revision.current, answers: latestAnswers.current, submit: false }, undefined, true).catch(() => {})
      }
    }
  }, [id])

  const save = useCallback(async (submit = false, mode: 'auto' | 'manual' | 'submit' = submit ? 'submit' : 'manual') => {
    if (!data || saving.current || data.submitted) return
    const snapshot = latestAnswers.current
    saving.current = true; setSavingState(mode); setError('')
    try {
      const a = await api<Attempt>(base + '/attempts/' + id + '/answers', 'POST', { version: revision.current, answers: snapshot, submit })
      revision.current = a.version
      setData(a)
      if (latestAnswers.current === snapshot) dirty.current = false
      setNotice(tr('Đã lưu', 'Saved'))
    } catch (e) { setError((e as Error).message) }
    finally { saving.current = false; setSavingState('') }
  }, [data, id, tr])

  useEffect(() => {
    if (!dirty.current || data?.submitted || savingState !== '') return
    const timer = setTimeout(() => void save(false, 'auto'), 800)
    return () => clearTimeout(timer)
  }, [answers, savingState, data?.submitted, save])

  const submitting = savingState === 'submit'
  const manualSaving = savingState === 'manual'

  if (!data) {
    return (
      <main className="dokkai-page" id="main-content" aria-busy={!error}>
        <ActionLink icon="back" to="/readings/jlpt">{tr('Thư viện', 'Library')}</ActionLink>
        {error ? <p className="dokkai-error" role="alert">{t(error)}</p> : <SkeletonDetail hasSidebar label={tr('Đang tải bài đọc…', 'Loading reading…')} />}
      </main>
    )
  }

  return (
    <main className="dokkai-page" id="main-content">
      <ActionLink icon="back" to="/readings/jlpt">{tr('Thư viện', 'Library')}</ActionLink>
      <header>
        <span className="dokkai-eyebrow">AI · 読解</span>
        <h1 lang="ja">{data.title}</h1>
        <div className="dokkai-actions">
          <ActionButton icon="flag" onClick={() => { setReportError(''); setReport(null) }}>{tr('Báo lỗi bài', 'Report article')}</ActionButton>
          {data.submitted && <strong>{tr('Kết quả', 'Result')}: {data.score}/{data.questions.length} · {Math.round((data.score ?? 0) / data.questions.length * 100)}%</strong>}
        </div>
      </header>
      {error && <p className="dokkai-error" role="alert">{t(error)}</p>}
      <div className="dokkai-attempt-strip">
        <span>読解 · {tr('Luyện đọc', 'Reading practice')}</span>
        <strong>{answers.filter(x => x !== null).length}/{answers.length} {tr('câu đã trả lời', 'answered')}</strong>
        <span>{tr('Không giới hạn thời gian', 'No time limit')}</span>
      </div>
      <div className="dokkai-study">
        <article className="dokkai-panel dokkai-passage" lang="ja">
          <div className="dokkai-panel-label">本文 · {tr('Bài đọc', 'Passage')}</div>
          {data.passages.map((p, n) => (
            <section key={n}>
              {data.passages.length > 1 && <h2>{n === 0 ? 'A' : 'B'}</h2>}
              <div className="dokkai-paragraphs">{readingParagraphs(p).map((paragraph, i) => <p key={i}>{paragraph}</p>)}</div>
            </section>
          ))}
        </article>
        <section className="dokkai-question-column">
          <div className="dokkai-panel-label">設問 · {tr('Câu hỏi', 'Questions')}</div>
          {data.questions.map((q, n) => (
            <section className="dokkai-panel dokkai-question-card" role="group" aria-labelledby={'dokkai-question-' + n} key={n}>
              <h2 className="dokkai-question-title" id={'dokkai-question-' + n} lang="ja"><span className="dokkai-question-number">{n + 1}</span><span>{q.prompt}</span></h2>
              {q.options.map((o, k) => (
                <label className={'dokkai-option' + (answers[n] === k ? ' selected' : '') + (data.submitted && q.correct === k ? ' is-correct' : data.submitted && answers[n] === k ? ' is-incorrect' : '')} key={k}>
                  <input type="radio" name={'q' + n} checked={answers[n] === k} disabled={data.submitted || submitting} onChange={() => { dirty.current = true; setAnswers(prev => prev.map((a, i) => i === n ? k : a)) }} />
                  <span className="dokkai-choice-index" aria-hidden="true">{String.fromCharCode(65 + k)}</span>
                  <span lang="ja">{o}</span>
                  {data.submitted && q.correct === k && <span className="dokkai-answer-mark"><ActionIcon name="check" size={14} /> {tr('Đáp án đúng', 'Correct answer')}</span>}
                  {data.submitted && answers[n] === k && q.correct !== k && <span className="dokkai-answer-mark"><ActionIcon name="close" size={14} /> {tr('Bạn đã chọn', 'Your answer')}</span>}
                </label>
              ))}
              {data.submitted && (
                <div className="dokkai-feedback">
                  <strong>{tr('Đáp án đúng', 'Correct answer')}: {(q.correct ?? 0) + 1}</strong>
                  <p>{lang === 'vi' ? (q.explanationVi || q.explanationEn) : (q.explanationEn || q.explanationVi)}</p>
                  <blockquote lang="ja">{q.evidence}</blockquote>
                  <ActionButton icon="flag" onClick={() => { setReportError(''); setReport(n) }}>{tr('Báo lỗi câu này', 'Report question')}</ActionButton>
                </div>
              )}
            </section>
          ))}
          <div className="dokkai-submit-panel">
            <progress aria-label={tr('Tiến trình trả lời', 'Answer progress')} max={answers.length} value={answers.filter(x => x !== null).length} />
            <p>{answers.filter(x => x !== null).length}/{answers.length} · <span role="status">{savingState === 'auto' ? tr('Đang tự lưu…', 'Autosaving…') : notice}</span></p>
            {!data.submitted && (
              <div className="dokkai-actions">
                <ActionButton icon="save" pending={manualSaving} disabled={submitting} onClick={() => void save(false, 'manual')}>{tr('Lưu bài', 'Save progress')}</ActionButton>
                <ActionButton icon="check" variant="primary" pending={submitting} disabled={answers.some(x => x === null) || manualSaving} onClick={() => void save(true, 'submit')}>{tr('Nộp bài', 'Submit answers')}</ActionButton>
              </div>
            )}
          </div>
        </section>
      </div>
      {report !== undefined && (
        <FlashcardModal title={tr('Báo lỗi nội dung', 'Report an issue')} busy={reportBusy} onClose={() => setReport(undefined)}>
          <div className="dokkai-modal-form">
            <label>
              {tr('Lý do', 'Reason')}
              <FilterSelect value={reason} onChange={e => setReason(e.target.value)}>
                {[['answer', 'Sai đáp án', 'Incorrect answer'], ['content', 'Sai nội dung', 'Incorrect content'], ['ambiguous', 'Câu hỏi mơ hồ', 'Ambiguous question'], ['level', 'Sai cấp độ', 'Wrong level'], ['inappropriate', 'Không phù hợp', 'Inappropriate'], ['other', 'Khác', 'Other']].map(([v, vi, en]) => <option key={v} value={v}>{tr(vi, en)}</option>)}
              </FilterSelect>
            </label>
            <label>
              {tr('Mô tả', 'Description')}
              <textarea maxLength={2000} rows={4} value={description} onChange={e => setDescription(e.target.value)} />
            </label>
            {reportError && <p className="dokkai-error" role="alert">{t(reportError)}</p>}
            <div className="dokkai-actions">
              <ActionButton icon="mail" variant="primary" pending={reportBusy} onClick={async () => {
                if (reportBusy) return
                setReportBusy(true); setReportError('')
                try {
                  await api(base + '/' + data.articleId + '/reports', 'POST', { question: report, reason, description })
                  setReport(undefined); setDescription(''); setNotice(tr('Đã gửi báo lỗi', 'Report sent'))
                } catch (e) { setReportError((e as Error).message) }
                finally { setReportBusy(false) }
              }}>{tr('Gửi báo lỗi', 'Send report')}</ActionButton>
              <ActionButton icon="close" disabled={reportBusy} onClick={() => setReport(undefined)}>{tr('Đóng', 'Close')}</ActionButton>
            </div>
          </div>
        </FlashcardModal>
      )}
    </main>
  )
}

export { default as AdminAiUsagePage } from './AiUsagePage'

export function AdminDokkaiPage({ usageOnly = false }: { usageOnly?: boolean }) {
  const tr = useText()
  const [tab, setTab] = useState(usageOnly ? 'usage' : 'settings')
  const [config, setConfig] = useState<Config>(), [jobs, setJobs] = useState<Job[]>([]), [articles, setArticles] = useState<Article[]>([]), [reports, setReports] = useState<Report[]>([]), [usage, setUsage] = useState<Usage[]>([])
  const [loadedTabs, setLoadedTabs] = useState<Record<string, boolean>>({})
  const [loadingTab, setLoadingTab] = useState(true)
  const [error, setError] = useState(''), [busy, setBusy] = useState(false), [page, setPage] = useState(1), [models, setModels] = useState<string[]>([])
  const [inspect, setInspect] = useState<{ id: string; text: string }>(), [inspectError, setInspectError] = useState(''), [inspectBusy, setInspectBusy] = useState(false)
  const controllerRef = useRef<AbortController | null>(null)

  const loadTab = useCallback(async (target: string, force = false) => {
    if (!force && loadedTabs[target]) return
    controllerRef.current?.abort()
    const controller = new AbortController()
    controllerRef.current = controller
    setLoadingTab(true); setError('')
    try {
      if (target === 'usage') {
        const u = await api<Usage[]>(base + '/admin/usage', 'GET', undefined, controller.signal)
        if (!controller.signal.aborted) { setUsage(u); setLoadedTabs(prev => ({ ...prev, usage: true })) }
      } else if (target === 'settings') {
        const [s, m] = await Promise.all([
          api<Config>(base + '/admin/settings', 'GET', undefined, controller.signal),
          api<string[]>(base + '/admin/models', 'GET', undefined, controller.signal),
        ])
        if (!controller.signal.aborted) { setConfig(s); setModels(m); setLoadedTabs(prev => ({ ...prev, settings: true })) }
      } else if (target === 'jobs') {
        const j = await api<Job[]>(base + '/admin/jobs', 'GET', undefined, controller.signal)
        if (!controller.signal.aborted) { setJobs(j); setLoadedTabs(prev => ({ ...prev, jobs: true })) }
      } else if (target === 'articles') {
        const a = await api<Article[]>(base + '/admin/articles', 'GET', undefined, controller.signal)
        if (!controller.signal.aborted) { setArticles(a); setLoadedTabs(prev => ({ ...prev, articles: true })) }
      } else if (target === 'reports') {
        const r = await api<Report[]>(base + '/admin/reports', 'GET', undefined, controller.signal)
        if (!controller.signal.aborted) { setReports(r); setLoadedTabs(prev => ({ ...prev, reports: true })) }
      }
    } catch (e) {
      if (!controller.signal.aborted) setError((e as Error).message)
    } finally {
      if (!controller.signal.aborted) setLoadingTab(false)
    }
  }, [loadedTabs])

  useEffect(() => {
    void loadTab(tab)
    return () => { controllerRef.current?.abort() }
  }, [tab, loadTab])

  async function run(action: () => Promise<unknown>, refreshTab = tab) {
    if (busy) return
    setBusy(true); setError('')
    try { await action(); await loadTab(refreshTab, true) }
    catch (e) { setError((e as Error).message) }
    finally { setBusy(false) }
  }

  async function openInspect(articleId: string) {
    if (busy || inspectBusy) return
    setInspectBusy(true); setError(''); setInspectError('')
    try {
      const detail = await api(base + '/admin/articles/' + articleId)
      setInspect({ id: articleId, text: JSON.stringify(detail, null, 2) })
    } catch (e) { setError((e as Error).message) }
    finally { setInspectBusy(false) }
  }

  async function saveInspect() {
    if (!inspect || inspectBusy) return
    let parsed: unknown
    try { parsed = JSON.parse(inspect.text) }
    catch { setInspectError('JSON không hợp lệ. Hãy kiểm tra lại cú pháp trước khi lưu.'); return }
    setInspectBusy(true); setInspectError('')
    try {
      await api(base + '/admin/articles/' + inspect.id, 'PUT', parsed)
      setInspect(undefined)
      await loadTab('articles', true)
    } catch (e) { setInspectError((e as Error).message) }
    finally { setInspectBusy(false) }
  }

  const rows = tab === 'jobs' ? jobs : tab === 'articles' ? articles : tab === 'reports' ? reports : usage
  const total = Math.max(1, Math.ceil(rows.length / 25))
  const isInitialLoading = loadingTab && !loadedTabs[tab]

  return (
    <main className="admin-page dokkai-page" id="main-content" aria-busy={loadingTab}>
      <header className="dokkai-admin-heading">
        <span className="dokkai-eyebrow">OHLAJAPA · ADMIN</span>
        <h1>{usageOnly ? 'AI Usage' : 'AI Dokkai'}</h1>
        <p>{usageOnly ? tr('Theo dõi các lần gọi AI và token thực tế của Dokkai.', 'Monitor Dokkai AI requests and actual token usage.') : tr('Quản lý cấu hình tạo bài, hàng chờ, bài đọc và báo lỗi.', 'Manage generation settings, jobs, articles and reports.')}</p>
      </header>
      {!usageOnly && <ActionLink icon="plus" to="/readings/jlpt">{tr('Tạo bài luyện đọc', 'Generate reading practice')}</ActionLink>}
      <nav className="dokkai-actions">
        {(!usageOnly ? [['settings', 'Cấu hình', 'Settings'], ['jobs', 'Hàng chờ', 'Jobs'], ['articles', 'Bài đọc', 'Articles'], ['reports', 'Báo lỗi', 'Reports']] : []).map(([v, vi, en]) => (
          <ActionButton key={v} icon={v === 'jobs' ? 'clock' : v === 'articles' ? 'book' : v === 'reports' ? 'flag' : 'settings'} className={tab === v ? 'is-selected' : ''} aria-pressed={tab === v} onClick={() => { setTab(v); setPage(1) }}>{tr(vi, en)}</ActionButton>
        ))}
        <ActionButton icon="retry" pending={loadingTab || busy} onClick={() => void loadTab(tab, true)}>{tr('Tải lại', 'Refresh')}</ActionButton>
      </nav>
      {error && <div className="admin-error" role="alert"><p>{t(error)}</p></div>}
      {usageOnly && (isInitialLoading ? <SkeletonDashboard stats={4} /> : (
        <div className="dokkai-stat-grid">
          {[{ label: tr('Lần gọi đã ghi nhận', 'Recorded calls'), value: usage.length }, { label: tr('Thành công', 'Successful'), value: usage.filter(u => u.status === 'Succeeded').length }, { label: 'Input tokens', value: usage.some(u => u.inputTokens !== null) ? usage.reduce((s, u) => s + (u.inputTokens ?? 0), 0) : '—' }, { label: 'Output tokens', value: usage.some(u => u.outputTokens !== null) ? usage.reduce((s, u) => s + (u.outputTokens ?? 0), 0) : '—' }].map(stat => (
            <article key={stat.label} className="dokkai-panel"><span>{stat.label}</span><strong>{stat.value.toLocaleString()}</strong></article>
          ))}
          <p className="dokkai-muted">{tr('Thống kê theo tối đa 1.000 bản ghi gần nhất. Token thiếu metadata không được tính vào tổng.', 'Statistics cover up to 1,000 latest records. Missing token metadata is excluded from totals.')}</p>
        </div>
      ))}
      {tab === 'settings' && (isInitialLoading ? <SkeletonTable rows={4} /> : config && (
        <form className="dokkai-panel" onSubmit={e => { e.preventDefault(); void run(() => api(base + '/admin/settings', 'PUT', config), 'settings') }}>
          <div className="dokkai-filters">
            <label className="dokkai-toggle"><input type="checkbox" checked={config.enabled} onChange={e => setConfig({ ...config, enabled: e.target.checked })} />{tr('Nhận yêu cầu mới', 'Accept new jobs')}</label>
            <label className="dokkai-toggle"><input type="checkbox" checked={config.paused} onChange={e => setConfig({ ...config, paused: e.target.checked })} />{tr('Tạm dừng xử lý', 'Pause processing')}</label>
            <label>Model<FilterSelect value={config.model} onChange={e => setConfig({ ...config, model: e.target.value })}>{models.map(m => <option key={m}>{m}</option>)}</FilterSelect></label>
            {(['dailyLimit', 'concurrency', 'requestsPerMinute', 'capacity', 'timeoutSeconds', 'retries', 'lifetimeMinutes'] as const).map(k => (
              <label key={k}>
                {({ dailyLimit: tr('Bài/user/ngày', 'Generations/user/day'), concurrency: tr('Request đồng thời', 'Concurrent requests'), requestsPerMinute: tr('Request/phút', 'Requests/minute'), capacity: tr('Sức chứa hàng chờ', 'Queue capacity'), timeoutSeconds: tr('Timeout (giây)', 'Timeout (seconds)'), retries: tr('Số lần thử lại', 'Retries'), lifetimeMinutes: tr('Thời hạn job (phút)', 'Job lifetime (minutes)') })[k]}
                <input type="number" required min={k === 'retries' ? 0 : 1} max={k === 'retries' ? 1 : undefined} value={config[k]} onChange={e => setConfig({ ...config, [k]: +e.target.value })} />
              </label>
            ))}
          </div>
          <div className="dokkai-actions"><ActionButton type="submit" icon="save" variant="primary" pending={busy}>{tr('Lưu cấu hình', 'Save settings')}</ActionButton></div>
        </form>
      ))}
      {tab !== 'settings' && (isInitialLoading ? <SkeletonTable rows={5} /> : (
        <section className="dokkai-panel">
          <div className="dokkai-table">
            <table>
              <thead><tr><th>{tr('Nội dung', 'Item')}</th><th>{tr('Trạng thái', 'Status')}</th><th>{tr('Thao tác / Chi tiết', 'Actions / Details')}</th></tr></thead>
              <tbody>
                {tab === 'jobs' && (rows as Job[]).slice((page - 1) * 25, page * 25).map(j => (
                  <tr key={j.id}>
                    <td>N{j.level} · {j.topic}</td>
                    <td>{j.status} · {j.calls}<p>{j.error}</p></td>
                    <td><div className="dokkai-table-actions"><ActionButton icon="close" disabled={busy || !['Queued', 'Waiting'].includes(j.status)} onClick={() => void run(() => api(base + '/admin/jobs/' + j.id + '/cancel', 'POST'), 'jobs')}>{tr('Hủy', 'Cancel')}</ActionButton>{j.status === 'Failed' && <ActionButton icon="retry" disabled={busy} onClick={() => void run(() => api(base + '/admin/jobs/' + j.id + '/retry', 'POST'), 'jobs')}>{tr('Thử lại', 'Retry')}</ActionButton>}</div></td>
                  </tr>
                ))}
                {tab === 'articles' && (rows as Article[]).slice((page - 1) * 25, page * 25).map(a => (
                  <tr key={a.id}>
                    <td>N{a.level} · {a.title}<p>{a.topic}</p>{a.characterCount != null && <small>{tr('Ký tự thực tế / mục tiêu', 'Actual / target characters')}: {a.characterCount} / {a.targetLength}</small>}</td>
                    <td>{a.hidden ? tr('Đã ẩn', 'Hidden') : tr('Khả dụng', 'Available')}</td>
                    <td><div className="dokkai-table-actions"><ActionButton icon="eye" disabled={busy || inspectBusy} onClick={() => void openInspect(a.id)}>{tr('Xem / sửa phiên bản', 'Inspect / revise')}</ActionButton><ActionButton icon={a.hidden ? 'eye' : 'eyeOff'} disabled={busy} onClick={() => void run(() => api(base + '/admin/articles/' + a.id + '/hidden?hidden=' + !a.hidden, 'PUT'), 'articles')}>{a.hidden ? tr('Hiện lại', 'Restore') : tr('Ẩn khỏi random', 'Hide from random')}</ActionButton></div></td>
                  </tr>
                ))}
                {tab === 'reports' && (rows as Report[]).slice((page - 1) * 25, page * 25).map(r => (
                  <tr key={r.id}>
                    <td>{r.reason}<p>{r.description}</p><small>{r.articleId} · {r.question == null ? 'Article' : r.question + 1}</small></td>
                    <td>{r.status}</td>
                    <td><div className="dokkai-table-actions"><ActionButton icon="eye" disabled={busy || inspectBusy} onClick={() => void openInspect(r.articleId)}>{tr('Xem bài', 'Inspect article')}</ActionButton><FilterSelect aria-label="Report status" disabled={busy} value={r.status} onChange={e => void run(() => api(base + '/admin/reports/' + r.id + '?status=' + e.target.value, 'PUT'), 'reports')}>{['Open', 'Reviewing', 'Resolved', 'Dismissed'].map(s => <option key={s}>{s}</option>)}</FilterSelect></div></td>
                  </tr>
                ))}
                {tab === 'usage' && (rows as Usage[]).slice((page - 1) * 25, page * 25).map((u, n) => (
                  <tr key={u.jobId + n}>
                    <td>{u.model}<p>{new Date(u.createdAt).toLocaleString()}</p></td>
                    <td>{u.status}</td>
                    <td>Input: {u.inputTokens ?? '—'} · Output: {u.outputTokens ?? '—'} · Thinking: {u.thinkingTokens ?? '—'} · {u.durationMs}ms</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {!rows.length && <p>{tr('Chưa có dữ liệu.', 'No data yet.')}</p>}
          <nav className="dokkai-actions">
            <ActionButton icon="back" disabled={page <= 1} onClick={() => setPage(page - 1)}>{tr('Trước', 'Previous')}</ActionButton>
            <span>{page}/{total}</span>
            <ActionButton icon="next" disabled={page >= total} onClick={() => setPage(page + 1)}>{tr('Tiếp', 'Next')}</ActionButton>
          </nav>
        </section>
      ))}
      {inspect && (
        <FlashcardModal title={tr('Xem / sửa phiên bản bài', 'Inspect / revise article')} onClose={() => { setInspect(undefined); setInspectError('') }} busy={inspectBusy}>
          <div className="dokkai-modal-form">
            <p>{tr('Lưu sẽ tạo phiên bản mới; lịch sử cũ được giữ nguyên.', 'Saving creates a new version; existing history is preserved.')}</p>
            <textarea aria-label="Article JSON" rows={18} value={inspect.text} onChange={e => { setInspectError(''); setInspect({ ...inspect, text: e.target.value }) }} />
            {inspectError && <p className="dokkai-error" role="alert">{t(inspectError)}</p>}
            <div className="dokkai-actions">
              <ActionButton icon="save" variant="primary" pending={inspectBusy} onClick={() => void saveInspect()}>{tr('Lưu phiên bản mới', 'Save new version')}</ActionButton>
              <ActionButton icon="close" disabled={inspectBusy} onClick={() => { setInspect(undefined); setInspectError('') }}>{tr('Đóng', 'Close')}</ActionButton>
            </div>
          </div>
        </FlashcardModal>
      )}
    </main>
  )
}
