import PracticeDashboard, { type PracticeHistory } from '../components/PracticeDashboard'
import FilterSelect from '../components/FilterSelect'
import ActionButton, { ActionLink } from '../components/ActionButton'
import ActionIcon from '../components/ActionIcon'
import WritingSummary from '../components/WritingSummary'
import { LearningIcon, LearningStamp } from '../components/LearningDecor'
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { learningRequest, type Dashboard, type LearningSettings, type NotebookEntry, type PersonalReading, type Quiz, type ReviewQueue, type ReviewState } from '../api/learningApi'
import type { WritingProgress } from '../api/writingApi'
import { useLearning } from '../components/useLearning'
import { SkeletonDashboard, SkeletonDetail, SkeletonRows } from '../components/LoadingSkeleton'
import FlashcardModal from '../components/FlashcardModal'
import { NotebookButton, NotebookEditor } from '../components/NotebookComposer'
import { FlashcardButton, srsChanged } from '../components/FlashcardComposer'
import { translate as t, useUiLanguage } from '../i18n/language'

import '../styles/learning.css'

function Frame({ title, subtitle, children }: { title: string; subtitle?: string; children: ReactNode }) {
  const mark = title === 'Góc học tập' ? '学' : title === 'Sổ từ của tôi' ? '帳' : title === 'Bài đọc của tôi' ? '読' : title === 'Ôn theo lịch' ? '復' : '問'
  return (
    <main id="main-content" className="container learn-page" tabIndex={-1}>
      <header className="learn-heading">
        <div>
          <span lang="ja" className="learn-eyebrow">一歩ずつ · OhlaJapa</span>
          <h1>{t(title)}</h1>
          {subtitle && <p>{t(subtitle)}</p>}
        </div>
        <LearningStamp mark={mark} />
      </header>
      {children}
    </main>
  )
}

function Feedback({ error, retry }: { error?: string; retry: () => void }) {
  return error ? <div className="learn-feedback" role="alert"><p>{t(error)}</p><ActionButton icon="retry" onClick={retry}>{t('Thử lại')}</ActionButton></div> : null
}

function Empty({ children }: { children: ReactNode }) {
  return (
    <section className="learn-empty">
      <div className="learn-empty-art" aria-hidden="true">
        <img src="/study-neko.svg" alt="" width="180" height="135" />
        <span lang="ja">ひとつずつ</span>
      </div>
      <div className="learn-empty-copy">{children}</div>
    </section>
  )
}

export function DashboardPage() {
  useUiLanguage()
  const { data, error, loading, reload, update } = useLearning<Dashboard>('me/dashboard', ['flashcards-changed', 'srs-changed'])
  const practiceState = useLearning<PracticeHistory>('me/practice-history?kind=all&status=all&page=1&pageSize=10')
  const writingState = useLearning<WritingProgress>('me/writing-practice/progress', 'writing-changed')
  const [tab, setTab] = useState(new URLSearchParams(window.location.search).get('tab') === 'practice' ? 'practice' : 'overview')
  const [notice, setNotice] = useState('')
  const initialized = useRef(false)

  useEffect(() => {
    if (!data || data.settings.version !== '00000000-0000-0000-0000-000000000000' || initialized.current) return
    initialized.current = true
    const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone || 'Asia/Ho_Chi_Minh'
    void learningRequest<LearningSettings>('me/learning-settings', 'PUT', { ...data.settings, timeZone })
      .then(updated => update({ ...data, settings: updated }))
      .catch(() => { /* Keep current view without cascading reloads if timezone sync fails. */ })
  }, [data, update])

  return (
    <Frame title="Góc học tập" subtitle="Tiếp tục từ nơi bạn đã dừng.">
      <nav className="learn-tabs" aria-label={t('Góc học tập')}>
        {[['overview', 'Tổng quan'], ['practice', 'Lịch sử bài làm'], ['history', 'Hoạt động'], ['settings', 'Cài đặt học tập']].map(([key, label]) => (
          <button key={key} aria-pressed={tab === key} onClick={() => setTab(key)}>{t(label)}</button>
        ))}
      </nav>
      {notice && <p role="status">{t(notice)}</p>}
      {tab === 'practice' && <PracticeDashboard defaultState={practiceState} />}
      {tab !== 'practice' && loading && <SkeletonDashboard stats={3} label={t('Đang tải dữ liệu…')} />}
      {tab !== 'practice' && <Feedback error={error} retry={reload} />}
      {data && tab === 'overview' && (
        <>
          <PracticeDashboard overview defaultState={practiceState} />
          <section className="learn-today">
            <div>
              <span>{t('Hôm nay')}</span>
              <h2>{data.due} {t('thẻ đến hạn')}</h2>
              <p>{t('Có thể học thêm {0} thẻ mới.', [data.newAvailable])}</p>
              <ActionLink icon="play" className="btn btn--primary" to="/flashcards/review">{t('Bắt đầu ôn')}</ActionLink>
            </div>
            <div className="learn-goal">
              <strong>{data.reviewed}<small> / {data.settings.dailyGoal}</small></strong>
              <p>{t('thẻ đã ôn hôm nay')}</p>
              <progress max={data.settings.dailyGoal} value={Math.min(data.reviewed, data.settings.dailyGoal)} aria-label={t('Mục tiêu hôm nay')} />
            </div>
          </section>
          <div className="learn-stats">
            <article className={`learn-streak${data.streak ? ' is-active' : ''}`} aria-label={t('Chuỗi học tập')}>
              <div className="learn-stat-top"><span className="learn-stat-icon"><LearningIcon name="flame" /></span><strong>{data.streak}</strong></div>
              <span>{t('ngày liên tiếp')}</span>
              <small>{t(data.streak ? 'Giữ nhịp học của bạn' : 'Một lần ôn để bắt đầu')}</small>
            </article>
            <article>
              <div className="learn-stat-top"><span className="learn-stat-icon"><LearningIcon name="book" /></span><strong>{data.known}</strong></div>
              <span>{t('mục từ đã biết')}</span>
              <small>{t('Do bạn đánh dấu trong sổ từ')}</small>
            </article>
            <article>
              <div className="learn-stat-top"><span className="learn-stat-icon"><LearningIcon name="spark" /></span><strong>{data.activity.slice(-7).reduce((a, x) => a + x.count, 0)}</strong></div>
              <span>{t('hoạt động trong 7 ngày')}</span>
              <small>{t('Từng chút tiến bộ, mỗi ngày')}</small>
            </article>
          </div>
          <WritingSummary state={writingState} />
          <section className="learn-section">
            <div className="learn-section-header">
              <h2>{t('Nhịp học 30 ngày')}</h2>
              <div className="learn-activity-legend" aria-hidden="true">
                <span>{t('Ít')}</span>
                <i className="learn-activity-swatch" />
                <i className="learn-activity-swatch has-activity" />
                <span>{t('Nhiều')}</span>
              </div>
            </div>
            <div className="learn-activity" role="list" aria-label={t('Hoạt động học tập')}>
              {data.activity.map(x => (
                <span role="listitem" key={x.date} className={x.count ? 'has-activity' : ''} title={`${x.date}: ${x.count}`} aria-label={`${x.date}: ${x.count}`}>
                  <span className="sr-only">{x.date}: {x.count}</span>
                </span>
              ))}
            </div>
            <p className="learn-muted">{t('Một hoạt động là ôn thẻ, hoàn thành Quiz hoặc đánh dấu đọc xong.')}</p>
          </section>
          <section className="learn-section">
            <h2>{t('Đọc tiếp')}</h2>
            {data.continueReading.length ? (
              <div className="learn-list">
                {data.continueReading.map(x => (
                  <Link key={x.articleId} to={`/readings/${x.articleId}?resume=1`}>
                    <strong lang="ja">{x.title}</strong>
                    <span>{Math.round(x.maxProgress ?? 0)}% →</span>
                  </Link>
                ))}
              </div>
            ) : (
              <p>{t('Chưa có bài đang đọc.')} <ActionLink icon="book" to="/readings">{t('Khám phá bài đọc')}</ActionLink></p>
            )}
          </section>
        </>
      )}
      {data && tab === 'history' && (
        <section className="learn-section">
          <h2>{t('Hoạt động gần đây')}</h2>
          {data.history.length ? (
            <ol className="learn-history">
              {data.history.map(x => <li key={x.id}><span>{t(x.kind)}</span><strong>{x.title}</strong><time dateTime={x.occurredAt}>{x.localDate}</time></li>)}
            </ol>
          ) : (
            <Empty><p>{t('Chưa có hoạt động học tập.')}</p></Empty>
          )}
        </section>
      )}
      {data && tab === 'settings' && (
        <SettingsForm
          key={data.settings.version}
          settings={data.settings}
          saved={updated => { setNotice('Đã lưu cài đặt.'); update({ ...data, settings: updated }) }}
        />
      )}
    </Frame>
  )
}

function SettingsForm({ settings, saved }: { settings: LearningSettings; saved: (next: LearningSettings) => void }) {
  const [form, setForm] = useState(settings)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [done, setDone] = useState(false)

  async function submit() {
    if (busy) return
    setBusy(true); setError('')
    try {
      const value = await learningRequest<LearningSettings>('me/learning-settings', 'PUT', form)
      setForm(value); setDone(true); saved(value)
    } catch (e) { setError((e as Error).message) }
    finally { setBusy(false) }
  }

  return (
    <form className="learn-form learn-section" onSubmit={e => { e.preventDefault(); void submit() }}>
      <h2>{t('Cài đặt học tập')}</h2>
      <label>{t('Mục tiêu thẻ mỗi ngày')}<input type="number" min="1" max="500" required value={form.dailyGoal} onChange={e => setForm({ ...form, dailyGoal: Number(e.target.value) })} /></label>
      <label>{t('Giới hạn thẻ mới mỗi ngày')}<input type="number" min="0" max="100" required value={form.newCardsPerDay} onChange={e => setForm({ ...form, newCardsPerDay: Number(e.target.value) })} /></label>
      <label>{t('Múi giờ')}<input required value={form.timeZone} onChange={e => setForm({ ...form, timeZone: e.target.value })} /></label>
      <p className="learn-muted">{t('Đổi múi giờ không thay đổi ngày của lịch sử đã lưu.')}</p>
      {error && <p role="alert">{t(error)}</p>}
      {done && <p role="status">{t('Đã lưu cài đặt.')}</p>}
      <div className="learn-actions">
        <ActionButton icon="clock" type="button" onClick={() => setForm({ ...form, timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone })}>{t('Dùng múi giờ thiết bị')}</ActionButton>
        <ActionButton icon="save" pending={busy} className="btn btn--primary" disabled={busy}>{t(busy ? 'Đang lưu…' : 'Lưu cài đặt')}</ActionButton>
      </div>
    </form>
  )
}

export function NotebookPage() {
  const language = useUiLanguage()
  const [q, setQ] = useState(''), [term, setTerm] = useState(''), [kind, setKind] = useState(''), [status, setStatus] = useState(''), [offset, setOffset] = useState(0)
  const [editor, setEditor] = useState<NotebookEntry | 'new' | null>(null)
  const [remove, setRemove] = useState<NotebookEntry | null>(null)
  const [busy, setBusy] = useState(false), [actionError, setActionError] = useState('')
  const params = new URLSearchParams({ q, offset: String(offset) })
  if (kind) params.set('kind', kind)
  if (status) params.set('status', status)
  const { data, error, loading, refreshing, reload } = useLearning<{ items: NotebookEntry[]; total: number }>('me/notebook?' + params, 'notebook-changed')

  async function erase() {
    if (!remove || busy) return
    setBusy(true); setActionError('')
    try { await learningRequest('me/notebook/' + remove.id + '?version=' + remove.version, 'DELETE'); setRemove(null); reload() }
    catch (e) { setActionError((e as Error).message) }
    finally { setBusy(false) }
  }

  return (
    <Frame title="Sổ từ của tôi" subtitle="Gom những từ bạn muốn ghi nhớ, theo cách riêng của bạn.">
      <div className="learn-actions">
        <ActionButton icon="plus" className="btn btn--primary" onClick={() => setEditor('new')}>{t('Thêm mục từ riêng')}</ActionButton>
        <ActionLink icon="play" to="/quiz">{t('Luyện từ đang học')}</ActionLink>
      </div>
      <form className="learn-filters" onSubmit={e => { e.preventDefault(); setQ(term); setOffset(0) }}>
        <label>{t('Tìm mục từ')}<input type="search" value={term} onChange={e => setTerm(e.target.value)} maxLength={100} /></label>
        <ActionButton icon="search" variant="primary" type="submit">{t('Tìm kiếm')}</ActionButton>
        <label>{t('Loại')}<FilterSelect value={kind} onChange={e => { setKind(e.target.value); setOffset(0) }}><option value="">{t('Mọi loại')}</option>{['vocabulary', 'kanji', 'manual'].map(x => <option key={x} value={x}>{t(x)}</option>)}</FilterSelect></label>
        <label>{t('Trạng thái')}<FilterSelect value={status} onChange={e => { setStatus(e.target.value); setOffset(0) }}><option value="">{t('Mọi trạng thái')}</option><option value="Learning">{t('Đang học')}</option><option value="Known">{t('Đã biết')}</option></FilterSelect></label>
      </form>
      <div aria-busy={loading || refreshing}>
        {loading && <SkeletonRows rows={4} label={t('Đang tải dữ liệu…')} />}
        <Feedback error={error} retry={reload} />
        {data && (
          <>
            <p className="learn-muted">{t('{0} mục từ', [data.total])}</p>
            {!data.items.length && (
              <Empty>
                <span className="learn-empty-kicker">{t(q || kind || status ? 'Đổi một chút, tìm lại nhé' : 'Sổ từ bắt đầu từ bạn')}</span>
                <h2>{t(q || kind || status ? 'Chưa có mục từ phù hợp' : 'Trang đầu tiên của sổ từ')}</h2>
                <p>{t('Lưu từ khi tra cứu, bôi đen khi đọc hoặc tự tạo một mục từ.')}</p>
                <div className="learn-actions">
                  {q || kind || status ? (
                    <ActionButton icon="filter" onClick={() => { setQ(''); setTerm(''); setKind(''); setStatus(''); setOffset(0) }}>{t('Xóa bộ lọc')}</ActionButton>
                  ) : (
                    <>
                      <ActionButton icon="plus" className="btn btn--primary" onClick={() => setEditor('new')}>{t('Tạo mục từ đầu tiên')}</ActionButton>
                      <ActionLink icon="book" to="/dictionary">{t('Khám phá từ điển')}</ActionLink>
                    </>
                  )}
                </div>
              </Empty>
            )}
            <div className="learn-notebook">
              {data.items.map(x => (
                <article key={x.id} className="learn-entry">
                  <header>
                    <div>
                      <span>{t(x.kind)} · {t(x.status === 'Known' ? 'Đã biết' : 'Đang học')}</span>
                      <h2 lang="ja">{x.word}</h2>
                      <p lang="ja">{x.reading}</p>
                    </div>
                    <FlashcardButton draft={{ front: x.word, back: (language === 'vi' ? x.vietnamese || x.english : x.english || x.vietnamese), reading: x.reading, example: x.context, notes: x.notes, sourceKind: x.kind, sourceId: x.sourceId }} />
                  </header>
                  <p>{language === 'vi' ? x.vietnamese || x.english : x.english || x.vietnamese}</p>
                  {x.notes && <p className="learn-note">{x.notes}</p>}
                  {x.context && <blockquote lang="ja">{x.context}</blockquote>}
                  <footer>
                    <ActionButton icon="edit" onClick={() => setEditor(x)}>{t('Sửa')}</ActionButton>
                    {x.sourceId && <ActionLink icon="book" to={(x.kind === 'kanji' ? '/kanji/' : '/dictionary/') + encodeURIComponent(x.sourceId)}>{t('Mở từ điển')}</ActionLink>}
                    <ActionButton icon="trash" onClick={() => { setActionError(''); setRemove(x) }}>{t('Xóa')}</ActionButton>
                  </footer>
                </article>
              ))}
            </div>
            {data.total > 20 && (
              <nav className="learn-actions learn-pagination" aria-label={t('Phân trang sổ từ')}>
                <ActionButton icon="back" disabled={offset === 0 || refreshing} onClick={() => setOffset(x => Math.max(0, x - 20))}>{t('Trước')}</ActionButton>
                <span>{Math.floor(offset / 20) + 1} / {Math.max(1, Math.ceil(data.total / 20))}</span>
                <ActionButton icon="next" disabled={offset + 20 >= data.total || refreshing} onClick={() => setOffset(x => x + 20)}>{t('Tiếp')}</ActionButton>
              </nav>
            )}
          </>
        )}
      </div>
      {editor && <NotebookEditor draft={editor === 'new' ? { word: '' } : editor} close={() => setEditor(null)} />}
      {remove && (
        <FlashcardModal title={t('Xóa mục từ?')} alert busy={busy} onClose={() => setRemove(null)}>
          <div className="learn-form">
            <p>{remove.word}</p>
            <p>{t('Flashcard đã tạo vẫn được giữ lại.')}</p>
            {actionError && <p role="alert">{t(actionError)}</p>}
            <div className="learn-actions">
              <ActionButton icon="close" onClick={() => setRemove(null)} disabled={busy}>{t('Hủy')}</ActionButton>
              <ActionButton icon="trash" variant="danger" pending={busy} onClick={() => void erase()} disabled={busy}>{t(busy ? 'Đang xóa…' : 'Xóa')}</ActionButton>
            </div>
          </div>
        </FlashcardModal>
      )}
    </Frame>
  )
}

export function MyReadingsPage() {
  useUiLanguage()
  const [filter, setFilter] = useState('InProgress')
  const { data, error, loading, refreshing, reload } = useLearning<PersonalReading[]>('me/readings?filter=' + filter)
  return (
    <Frame title="Bài đọc của tôi" subtitle="Những trang đã lưu và hành trình đọc của bạn.">
      <nav className="learn-tabs" aria-label={t('Lọc bài đọc')}>
        {[['InProgress', 'Đang đọc'], ['Completed', 'Đã đọc'], ['Bookmarked', 'Đã lưu']].map(([key, label]) => (
          <button key={key} aria-pressed={filter === key} onClick={() => setFilter(key)}>{t(label)}</button>
        ))}
      </nav>
      <div aria-busy={loading || refreshing}>
        {loading && <SkeletonRows rows={4} label={t('Đang tải bài đọc…')} />}
        <Feedback error={error} retry={reload} />
        {data && !data.length && <Empty><p>{t('Chưa có bài đọc trong mục này.')}</p><ActionLink icon="book" to="/readings">{t('Khám phá bài đọc')}</ActionLink></Empty>}
        <div className="learn-list">
          {data?.map(x => (
            <Link key={x.articleId} to={`/readings/${x.articleId}?resume=1`}>
              <LearningIcon name="book" />
              <div className="learn-reading-title">
                <strong lang="ja">{x.title}</strong>
                <small>{t(x.status === 'Completed' ? 'Đã đọc' : 'Đang đọc')}{x.bookmarked ? ' · ' + t('Đã lưu') : ''}</small>
              </div>
              <span>{Math.round(x.maxProgress ?? 0)}% →</span>
            </Link>
          ))}
        </div>
      </div>
    </Frame>
  )
}

function interval(seconds: number) { return seconds < 3600 ? t('{0} phút', [Math.round(seconds / 60)]) : t('{0} ngày', [Math.round(seconds / 86400)]) }

export function SrsReviewPage() {
  useUiLanguage()
  const { id } = useParams()
  const { data, error, loading, refreshing, reload } = useLearning<ReviewQueue>('flashcards/reviews' + (id ? '?deck=' + id : ''), ['flashcards-changed', 'srs-changed'])
  const [flipped, setFlipped] = useState(false)
  const [busy, setBusy] = useState(false)
  const [saveError, setSaveError] = useState('')
  const [completed, setCompleted] = useState(0)
  const operation = useRef<{ card: string; grade: string; id: string } | null>(null)
  const lock = useRef(false)
  const card = data?.items[0]

  async function grade(value: string) {
    if (!card || lock.current) return
    lock.current = true; setBusy(true); setSaveError('')
    if (operation.current?.card !== card.card || operation.current.grade !== value) {
      operation.current = { card: card.card, grade: value, id: crypto.randomUUID() }
    }
    try {
      await learningRequest('flashcards/reviews', 'POST', { operationId: operation.current.id, cardId: card.card, cardVersion: card.cardVersion, stateVersion: card.stateVersion, grade: value })
      setCompleted(x => x + 1); setFlipped(false); operation.current = null; reload()
    } catch (e) { setSaveError((e as Error).message) }
    finally { lock.current = false; setBusy(false) }
  }

  function refreshState() {
    setSaveError(''); operation.current = null; setFlipped(false); reload()
  }

  return (
    <Frame title="Ôn theo lịch" subtitle="Tự đánh giá sau khi xem đáp án. Mỗi lần ôn được lưu ngay.">
      <ActionLink icon="back" to={id ? '/flashcards/' + id : '/flashcards'}>{t('Bộ thẻ của tôi')}</ActionLink>
      <p className="learn-muted" role="status">{t('Đã ôn {0} thẻ trong lượt này.', [completed])}{data ? ' · ' + t('Còn {0} thẻ sẵn sàng.', [data.total]) : ''}</p>
      <div aria-busy={loading || refreshing || busy}>
        {loading && <SkeletonDetail label={t('Đang chuẩn bị thẻ…')} />}
        <Feedback error={error} retry={reload} />
        {!loading && data && !card && (
          <Empty>
            <h2>{t('Đã hết thẻ sẵn sàng')}</h2>
            <p>{t('Thẻ học lại sẽ xuất hiện khi đến hạn. Giới hạn thẻ mới áp dụng chung cho mọi bộ.')}</p>
            <div className="learn-complete-actions">
              <ActionButton icon="retry" onClick={reload}>{t('Kiểm tra lại')}</ActionButton>
              <ActionLink icon="home" to="/dashboard">{t('Về góc học tập')}</ActionLink>
            </div>
          </Empty>
        )}
        {card && (
          <>
            <button key={card.card} className={`fc-study-card fc-flip-card${flipped ? ' is-flipped' : ''}`} aria-pressed={flipped} aria-label={t(flipped ? 'Xem mặt trước' : 'Hiện đáp án')} disabled={busy} onClick={() => setFlipped(x => !x)}>
              <span className="fc-flip-inner">
                <span className="fc-flip-face fc-flip-front" aria-hidden={flipped}><span className="fc-study-side">{t(card.stage)}</span><span className="fc-study-main" lang="ja">{card.front}</span></span>
                <span className="fc-flip-face fc-flip-back" aria-hidden={!flipped}><span className="fc-study-main">{card.back}</span><span lang="ja">{card.reading}</span></span>
              </span>
            </button>
            {flipped && card.example && <p className="learn-section" lang="ja">{card.example}</p>}
            {!flipped ? (
              <div className="learn-reveal-wrap">
                <ActionButton icon="eye" className="btn btn--primary" onClick={() => setFlipped(true)}>{t('Hiện đáp án')}</ActionButton>
              </div>
            ) : (
              <div className="learn-grades" aria-busy={busy}>
                {card.intervals.map(x => (
                  <button key={x.grade} disabled={busy} onClick={() => void grade(x.grade)}>
                    <strong>{t(x.grade)}</strong>
                    <span>{interval(x.seconds)}</span>
                  </button>
                ))}
              </div>
            )}
            {saveError && (
              <div role="alert" className="learn-feedback">
                <p>{t(saveError)}</p>
                <div className="learn-actions">
                  {operation.current && <ActionButton icon="retry" pending={busy} disabled={busy} onClick={() => { if (operation.current) void grade(operation.current.grade) }}>{t('Thử lưu lại')}</ActionButton>}
                  <ActionButton icon="retry" disabled={busy} onClick={refreshState}>{t('Tải trạng thái mới')}</ActionButton>
                </div>
              </div>
            )}
          </>
        )}
      </div>
    </Frame>
  )
}

export function ReviewDeckSummary({ deckId }: { deckId?: string }) {
  useUiLanguage()
  const { data, loading } = useLearning<ReviewQueue>('flashcards/reviews' + (deckId ? '?deck=' + deckId : ''), ['flashcards-changed', 'srs-changed'])
  const [manage, setManage] = useState(false)
  return (
    <div className="learn-review-banner" aria-busy={loading}>
      <div>
        <strong>{t('Ôn ngắt quãng')}</strong>
        <p>{data ? t('{0} đến hạn · {1} thẻ mới', [data.due, data.newAvailable]) : loading ? t('Đang tải dữ liệu…') : t('Kiểm tra lịch ôn trong phiên học.')}</p>
      </div>
      <ActionLink icon="play" className="btn btn--primary" to={deckId ? `/flashcards/${deckId}/review` : '/flashcards/review'}>{t('Ôn thẻ đến hạn')}</ActionLink>
      {deckId && <ActionButton icon="settings" onClick={() => setManage(true)}>{t('Quản lý lịch ôn')}</ActionButton>}
      {manage && deckId && <ReviewManager deckId={deckId} close={() => setManage(false)} />}
    </div>
  )
}

function ReviewManager({ deckId, close }: { deckId: string; close: () => void }) {
  const { data, error, loading, reload } = useLearning<ReviewState[]>('flashcards/review-states?deck=' + deckId)
  const [reset, setReset] = useState<string | null>(null)
  const [busyId, setBusyId] = useState<string | null>(null)
  const [failure, setFailure] = useState('')
  const busy = busyId !== null

  async function action(x: ReviewState, act: string) {
    if (busy) return
    setBusyId(x.cardId + ':' + act); setFailure('')
    try {
      await learningRequest('flashcards/review-states/' + x.cardId, 'PUT', { action: act, version: x.state?.version })
      setReset(null); srsChanged(); reload()
    } catch (e) { setFailure((e as Error).message) }
    finally { setBusyId(null) }
  }

  return (
    <FlashcardModal title={t('Quản lý lịch ôn')} busy={busy} onClose={close}>
      <div className="learn-form">
        <Feedback error={error} retry={reload} />
        {failure && <p role="alert">{t(failure)}</p>}
        {loading && <SkeletonRows rows={3} compact label={t('Đang tải thẻ…')} />}
        {data?.map(x => (
          <div className="learn-manage-row" key={x.cardId}>
            <strong lang="ja">{x.front}</strong>
            <span>{t(x.state?.paused ? 'Đã tạm dừng' : x.state?.stage ?? 'New')}</span>
            <ActionButton icon={x.state?.paused ? 'play' : 'pause'} pending={busyId === x.cardId + ':' + (x.state?.paused ? 'resume' : 'pause')} disabled={busy} onClick={() => void action(x, x.state?.paused ? 'resume' : 'pause')}>{t(x.state?.paused ? 'Tiếp tục' : 'Tạm dừng')}</ActionButton>
            {reset === x.cardId ? (
              <>
                <span>{t('Đặt lại thành thẻ mới?')}</span>
                <ActionButton icon="check" pending={busyId === x.cardId + ':reset'} disabled={busy} onClick={() => void action(x, 'reset')}>{t('Xác nhận')}</ActionButton>
                <ActionButton icon="close" onClick={() => setReset(null)}>{t('Hủy')}</ActionButton>
              </>
            ) : (
              <ActionButton icon="retry" disabled={busy} onClick={() => setReset(x.cardId)}>{t('Đặt lại')}</ActionButton>
            )}
          </div>
        ))}
      </div>
    </FlashcardModal>
  )
}

export function QuizSetupPage() {
  const language = useUiLanguage()
  const navigate = useNavigate()
  const active = useLearning<Quiz & { active?: boolean }>('quiz/sessions/active')
  const [form, setForm] = useState({ subject: 'vocabulary', mode: 'meaning', level: 0, source: 'dictionary', count: 10 })
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [available, setAvailable] = useState<number | null>(null)
  const [abandon, setAbandon] = useState(false)

  async function start() {
    if (busy) return
    if (active.data?.id && !abandon) {
      setError('Đang có một phiên Quiz chưa hoàn thành. Hãy tiếp tục hoặc chọn hủy phiên cũ để tạo mới.')
      return
    }
    setBusy(true); setError(''); setAvailable(null)
    try {
      const q = await learningRequest<Quiz & { available?: number }>('quiz/sessions', 'POST', { ...form, language, abandonActive: abandon, activeId: active.data?.id })
      if (q.id) navigate('/quiz/' + q.id)
      else setAvailable(q.available ?? 0)
    } catch (e) { setError((e as Error).message) }
    finally { setBusy(false) }
  }

  return (
    <Frame title="Quiz" subtitle="Một lượt ngắn để luyện từ vựng và Kanji.">
      {active.data?.id && (
        <div className="learn-review-banner learn-quiz-active">
          <div>
            <p>{t('Bạn có một lượt Quiz chưa hoàn thành.')}</p>
            <label className="learn-checkbox"><input type="checkbox" checked={abandon} onChange={e => { setAbandon(e.target.checked); setError('') }} /><span>{t('Bỏ lượt cũ và tạo lượt mới')}</span></label>
          </div>
          <ActionLink icon="next" variant="primary" to={'/quiz/' + active.data.id}>{t('Tiếp tục Quiz')}</ActionLink>
        </div>
      )}
      <div className="learn-quiz-layout">
        <form className="learn-form learn-section learn-quiz-setup" onSubmit={e => { e.preventDefault(); void start() }}>
          <label>{t('Nội dung')}<FilterSelect value={form.subject} onChange={e => setForm({ ...form, subject: e.target.value, mode: 'meaning', level: e.target.value === 'kanji' ? 5 : 0 })}><option value="vocabulary">{t('Từ vựng')}</option><option value="kanji">Kanji</option></FilterSelect></label>
          <label>{t('Dạng câu hỏi')}<FilterSelect value={form.mode} onChange={e => setForm({ ...form, mode: e.target.value })}><option value="meaning">{t('Chọn nghĩa')}</option>{form.subject === 'vocabulary' && <option value="reading">{t('Chọn cách đọc')}</option>}</FilterSelect></label>
          <label>JLPT<FilterSelect value={form.level} onChange={e => setForm({ ...form, level: Number(e.target.value) })}><option value={0}>{t('Không lọc JLPT')}</option>{[5, 4, 3, 2, 1].map(n => <option key={n} value={n}>N{n}</option>)}</FilterSelect></label>
          <label>{t('Nguồn từ')}<FilterSelect value={form.source} onChange={e => setForm({ ...form, source: e.target.value })}><option value="dictionary">{t('Từ điển')}</option><option value="notebook">{t('Sổ từ · Đang học')}</option></FilterSelect></label>
          <p>{t('Mục từ tự nhập chưa được dùng làm câu hỏi. Quiz không thay đổi lịch ôn SRS.')}</p>
          {form.subject === 'vocabulary' && <p className="learn-quiz-level-note">{t('Nhiều từ vựng chưa có JLPT. Chọn Không lọc JLPT để dùng cả các từ này.')}</p>}
          <label>{t('Số câu')}<FilterSelect value={form.count} onChange={e => setForm({ ...form, count: Number(e.target.value) })}>{[5, 10, 20].map(n => <option key={n} value={n}>{n}</option>)}</FilterSelect></label>
          {available !== null && <p role="status">{t('Chỉ có {0} câu phù hợp. Hãy chọn lượt nhỏ hơn hoặc đổi nguồn/cấp độ.', [available])}</p>}
          {error && <p role="alert">{t(error)}</p>}
          <ActionButton icon="play" pending={busy || active.loading} className="btn btn--primary" disabled={busy || active.loading}>{t(busy ? 'Đang chuẩn bị…' : 'Bắt đầu Quiz')}</ActionButton>
        </form>
        <aside className="learn-companion">
          <span className="learn-companion-label">{t('Cùng ôn một chút nhé')}</span>
          <img src="/study-neko.svg" alt="" width="240" height="180" />
          <h2>{t('Một lượt nhỏ cho hôm nay')}</h2>
          <p>{t('Chọn cấp độ và nguồn từ phù hợp. Bạn có thể dừng và tiếp tục lượt Quiz bất cứ lúc nào.')}</p>
          <div className="learn-companion-meta">
            <span>JLPT <strong>{form.level ? `N${form.level}` : t('Mọi cấp độ')}</strong></span>
            <span><strong>{form.count}</strong> {t('câu hỏi')}</span>
          </div>
        </aside>
      </div>
    </Frame>
  )
}

export function QuizSessionPage() { const { id = '' } = useParams(); return <QuizSessionContent key={id} id={id} /> }

function QuizSessionContent({ id }: { id: string }) {
  useUiLanguage()
  const { data, error, loading, reload, update } = useLearning<Quiz>('quiz/sessions/' + id)
  const [shown, setShown] = useState<number | null>(null)
  const [busy, setBusy] = useState(false)
  const [failure, setFailure] = useState('')
  const lock = useRef(false)
  const operation = useRef<{ index: number; choice: number; id: string } | null>(null)
  const first = data?.questions.findIndex(q => q.answer === null) ?? -1
  const index = shown ?? (first < 0 ? 0 : first)
  const question = data?.questions[index]

  async function answer(choice: number) {
    if (!data || !question || lock.current || question.answer !== null) return
    lock.current = true; setBusy(true); setFailure('')
    if (operation.current?.index !== index || operation.current.choice !== choice) {
      operation.current = { index, choice, id: crypto.randomUUID() }
    }
    try {
      const saved = await learningRequest<Quiz>('quiz/sessions/' + id + '/answers', 'POST', { operationId: operation.current.id, index, choice, version: data.version })
      setShown(index); operation.current = null; update(saved)
    } catch (e) { setFailure((e as Error).message) }
    finally { lock.current = false; setBusy(false) }
  }

  function refreshQuiz() {
    setFailure(''); operation.current = null; reload()
  }

  return (
    <Frame title="Luyện Quiz">
      <ActionLink icon="back" to="/quiz">{t('Thiết lập Quiz')}</ActionLink>
      {loading && <SkeletonDetail label={t('Đang chuẩn bị thẻ…')} />}
      <Feedback error={error} retry={reload} />
      {data && data.status !== 'Active' && (
        <section className="learn-section">
          <h2>{t(data.status === 'Completed' ? 'Hoàn thành Quiz' : 'Lượt Quiz đã kết thúc')}</h2>
          <p className="learn-quiz-score">{data.score} / {data.total}</p>
          <h3>{t('Câu cần ôn lại')}</h3>
          {data.questions.filter(x => x.answer !== x.correct).map((x, i) => (
            <div className="learn-wrong" key={i}>
              <Link to={(x.kind === 'kanji' ? '/kanji/' : '/dictionary/') + encodeURIComponent(x.sourceId)} lang="ja">{x.prompt}</Link>
              <span>{x.options[x.correct!]}</span>
              <NotebookButton draft={{ word: x.prompt, kind: x.kind, sourceId: x.sourceId }} />
            </div>
          ))}
          {data.score === data.total && <p>{t('Bạn đã trả lời đúng tất cả câu hỏi.')}</p>}
          <ActionLink icon="play" className="btn btn--primary" to="/quiz">{t('Luyện lượt mới')}</ActionLink>
        </section>
      )}
      {data?.status === 'Active' && question && (
        <section className="learn-question" aria-busy={busy}>
          <p>{t('Câu {0} / {1}', [index + 1, data.total])} · {data.level ? `N${data.level}` : t('Mọi cấp độ')}</p>
          <h2 lang="ja">{question.prompt}</h2>
          <p>{t(data.mode === 'reading' ? 'Chọn cách đọc' : 'Chọn nghĩa')}</p>
          <div className="learn-options">
            {question.options.map((option, i) => (
              <button key={i} disabled={busy || question.answer !== null} aria-pressed={question.answer === i} className={question.answer !== null ? (question.correct === i ? 'is-correct' : question.answer === i ? 'is-wrong' : '') : ''} onClick={() => void answer(i)}>
                <span>{String.fromCharCode(65 + i)}</span>{' '}{option}
                {question.answer !== null && question.correct === i && <strong><ActionIcon name="check" size={16} /> {t('Đáp án đúng')}</strong>}
              </button>
            ))}
          </div>
          {question.answer !== null && (
            <div role="status" className="learn-answer">
              <p>{t(question.answer === question.correct ? 'Chính xác!' : 'Chưa đúng. Đáp án đúng đã được đánh dấu.')}</p>
              <ActionButton icon="next" className="btn btn--primary" onClick={() => setShown(index + 1)}>{t('Câu tiếp theo')}</ActionButton>
            </div>
          )}
          {failure && (
            <div role="alert" className="learn-feedback">
              <p>{t(failure)}</p>
              <div className="learn-actions">
                {operation.current && <ActionButton icon="retry" pending={busy} disabled={busy} onClick={() => { if (operation.current) void answer(operation.current.choice) }}>{t('Thử lưu lại')}</ActionButton>}
                <ActionButton icon="retry" disabled={busy} onClick={refreshQuiz}>{t('Tải trạng thái mới')}</ActionButton>
              </div>
            </div>
          )}
        </section>
      )}
    </Frame>
  )
}
