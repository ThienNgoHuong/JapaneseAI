import { useAuth } from './AuthContext'
import '../styles/practice.css'
import { useState } from 'react'
import { useLearning } from './useLearning'
import { ActionLink } from './ActionButton'
import ActionButton from './ActionButton'
import FilterSelect from './FilterSelect'
import { SkeletonRows } from './LoadingSkeleton'
import { translate as t, useUiLanguage } from '../i18n/language'

export type PracticeHistoryItem = { id: string; kind: string; title: string; level: number; status: string; answered: number; total: number; score: number | null; at: string }
export type PracticeHistory = { items: PracticeHistoryItem[]; total: number; page: number; pageSize: number; completed: number; inProgress: number; continue: PracticeHistoryItem[] }
export type PracticeHistoryState = { data?: PracticeHistory; error?: string; loading: boolean; refreshing?: boolean; reload: () => void }

export default function PracticeDashboard({ overview = false, defaultState }: { overview?: boolean; defaultState?: PracticeHistoryState }) {
  const { user } = useAuth()
  const lang = useUiLanguage(), tr = (vi: string, en: string) => lang === 'vi' ? vi : en
  const [kind, setKind] = useState('all'), [status, setStatus] = useState('all'), [page, setPage] = useState(1)
  const isDefaultQuery = kind === 'all' && status === 'all' && page === 1
  const useShared = Boolean(defaultState && (overview || isDefaultQuery))
  const local = useLearning<PracticeHistory>(useShared ? '' : `me/practice-history?kind=${kind}&status=${status}&page=${page}&pageSize=10`)
  const { data, error, loading, refreshing, reload } = useShared ? defaultState! : local
  const href = (a: PracticeHistoryItem) => a.kind === 'dokkai' ? '/readings/jlpt/attempts/' + a.id : '/quiz/' + a.id

  if (overview) {
    return (
      <section className="practice-overview" aria-busy={loading}>
        <div className="practice-welcome">
          <img src="/study-neko.svg" alt="OhlaNeko" width="112" height="84" />
          <div>
            <span className="dokkai-eyebrow">OHLA NEKO · 一歩ずつ</span>
            <h2>{user?.displayName ? user.displayName : tr('Một bước nhỏ, một ngày tiến bộ', 'Small steps, daily progress')}</h2>
            <p>{tr('OhlaNeko sẵn sàng học cùng bạn.', 'OhlaNeko is ready to learn with you.')}</p>
            <ActionLink icon="dokkai" to="/readings/jlpt">JLPT Dokkai AI</ActionLink>
          </div>
          {data && typeof data.completed === 'number' && (
            <div className="practice-mini-stats">
              <strong>{data.completed}<small>{tr('bài hoàn thành', 'completed')}</small></strong>
              <strong>{data.inProgress ?? 0}<small>{tr('đang làm', 'in progress')}</small></strong>
            </div>
          )}
        </div>
        {data && Array.isArray(data.continue) && data.continue.length > 0 && (
          <div className="practice-resume">
            {data.continue.map(a => (
              <ActionLink key={a.kind + a.id} icon="play" to={href(a)}>
                {a.kind === 'dokkai' ? 'Dokkai' : 'Quiz'} · {a.title} · {a.answered}/{a.total}
              </ActionLink>
            ))}
          </div>
        )}
      </section>
    )
  }

  return (
    <section className="learn-section practice-history" aria-busy={loading || refreshing}>
      <h2>{tr('Lịch sử bài làm', 'Practice history')}</h2>
      <div className="dokkai-filters">
        <label>
          {tr('Loại bài', 'Practice type')}
          <FilterSelect value={kind} onChange={e => { setKind(e.target.value); setPage(1) }}>
            {['all', 'dokkai', 'quiz'].map(k => (
              <option key={k} value={k}>{k === 'all' ? tr('Tất cả', 'All') : k === 'dokkai' ? 'Dokkai' : 'Quiz'}</option>
            ))}
          </FilterSelect>
        </label>
        <label>
          {tr('Trạng thái', 'Status')}
          <FilterSelect value={status} onChange={e => { setStatus(e.target.value); setPage(1) }}>
            {[['all', 'Tất cả', 'All'], ['InProgress', 'Đang làm', 'In progress'], ['Completed', 'Hoàn thành', 'Completed'], ['Ended', 'Đã kết thúc', 'Ended']].map(([v, vi, en]) => (
              <option key={v} value={v}>{tr(vi, en)}</option>
            ))}
          </FilterSelect>
        </label>
      </div>
      {loading && <SkeletonRows rows={4} label={tr('Đang tải lịch sử bài làm…', 'Loading practice history…')} />}
      {error && (
        <div className="learn-feedback" role="alert">
          <p>{t(error)}</p>
          <ActionButton icon="retry" onClick={reload}>{tr('Thử lại', 'Retry')}</ActionButton>
        </div>
      )}
      {data && Array.isArray(data.items) && (
        <>
          <div className="practice-history-list">
            {data.items.map(a => (
              <article key={a.kind + a.id} className={'practice-history-item ' + a.status}>
                <span className="dokkai-level">{a.kind === 'dokkai' ? '読' : '問'}</span>
                <div>
                  <small>{a.kind === 'dokkai' ? 'Dokkai' : 'Quiz'} · {a.level ? 'N' + a.level : tr('Mọi cấp độ', 'All levels')}</small>
                  <h3>{a.title}</h3>
                  <time dateTime={a.at}>{new Date(a.at).toLocaleString(lang === 'vi' ? 'vi-VN' : 'en-GB')}</time>
                </div>
                <div className="practice-history-result">
                  <strong>{a.status === 'Completed' ? `${a.score}/${a.total}` : `${a.answered}/${a.total}`}</strong>
                  <span>{a.status === 'Completed' ? tr('Hoàn thành', 'Completed') : a.status === 'InProgress' ? tr('Đang làm', 'In progress') : tr('Đã kết thúc', 'Ended')}</span>
                </div>
                <ActionLink icon={a.status === 'InProgress' ? 'play' : 'eye'} to={href(a)}>
                  {a.status === 'InProgress' ? tr('Tiếp tục', 'Continue') : tr('Xem kết quả', 'View results')}
                </ActionLink>
              </article>
            ))}
          </div>
          {!data.items.length && (
            <div className="dokkai-empty">
              <img src="/study-neko.svg" alt="OhlaNeko" width="100" />
              <p>{tr('Chưa có lượt làm phù hợp.', 'No matching practice attempts.')}</p>
            </div>
          )}
          <nav className="dokkai-actions">
            <ActionButton icon="back" disabled={page === 1 || refreshing} onClick={() => setPage(page - 1)}>{tr('Trước', 'Previous')}</ActionButton>
            <span>{page}/{Math.max(1, Math.ceil(data.total / data.pageSize))}</span>
            <ActionButton icon="next" disabled={page * data.pageSize >= data.total || refreshing} onClick={() => setPage(page + 1)}>{tr('Tiếp', 'Next')}</ActionButton>
          </nav>
        </>
      )}
    </section>
  )
}
