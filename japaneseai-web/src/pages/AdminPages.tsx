import { useEffect, useRef, useState, type FormEvent } from 'react'
import { NavLink, Outlet } from 'react-router-dom'
import { useAuth } from '../components/AuthContext'
import { MeaningLanguageSelect } from '../components/MeaningLanguage'
import ActionButton, { ActionLink } from '../components/ActionButton'
import ActionIcon, { type ActionIconName } from '../components/ActionIcon'
import FilterSelect from '../components/FilterSelect'
import FlashcardModal from '../components/FlashcardModal'
import { SkeletonDashboard, SkeletonRows, SkeletonTable } from '../components/LoadingSkeleton'
import { useLearning } from '../components/useLearning'
import { renameUser, setUserStatus, type AdminUser, type AdminUserPage, type AdminOverview } from '../api/adminApi'
import { translate as t, useUiLanguage } from '../i18n/language'
import './AdminPages.css'

const sections: { to: string; title: string; icon: ActionIconName }[] = [
  { to: '/admin', title: 'Tổng quan', icon: 'home' },
  { to: '/admin/dokkai', title: 'AI Dokkai', icon: 'dokkai' },
  { to: '/admin/users', title: 'Người dùng', icon: 'user' },
  { to: '/admin/kanji-reviews', title: 'Bản dịch AI', icon: 'checkCircle' },
  { to: '/admin/ai', title: 'AI & Usage', icon: 'settings' },
]

export function AdminLayout() {
  useUiLanguage()
  const { user, signOut } = useAuth()
  const [menu, setMenu] = useState(false), [busy, setBusy] = useState(false), [error, setError] = useState('')
  const sidebarRef = useRef<HTMLElement>(null)
  const toggleRef = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    if (!menu) return
    const prevOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    sidebarRef.current?.querySelector<HTMLButtonElement>('.admin-drawer-close')?.focus()
    const keydown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setMenu(false)
    }
    const resize = () => { if (window.innerWidth > 760) setMenu(false) }
    document.addEventListener('keydown', keydown)
    window.addEventListener('resize', resize)
    return () => {
      document.body.style.overflow = prevOverflow
      document.removeEventListener('keydown', keydown)
      window.removeEventListener('resize', resize)
      toggleRef.current?.focus()
    }
  }, [menu])

  async function logout() {
    setBusy(true)
    try { await signOut() }
    catch (e) { setError((e as Error).message) }
    finally { setBusy(false) }
  }

  return (
    <div className="admin-shell">
      <a className="skip-link" href="#main-content">{t('Chuyển đến nội dung')}</a>
      {menu && <button type="button" className="admin-backdrop" aria-label={t('Đóng nền menu')} onClick={() => setMenu(false)} tabIndex={-1} />}
      <aside ref={sidebarRef} className={'admin-sidebar' + (menu ? ' is-open' : '')} id="admin-navigation" role={menu ? 'dialog' : undefined} aria-modal={menu || undefined} aria-label={t('Điều hướng Admin')}>
        <ActionButton icon="close" className="admin-drawer-close" onClick={() => setMenu(false)}>{t('Đóng menu')}</ActionButton>
        <NavLink to="/admin" className="admin-brand"><span lang="ja">管</span><div>OhlaJapa<small>{t('Quản trị hệ thống')}</small></div></NavLink>
        <nav aria-label={t('Điều hướng Admin')}>
          {sections.map(item => (
            <NavLink key={item.to} to={item.to} end={item.to === '/admin'} onClick={() => setMenu(false)}>
              <ActionIcon name={item.icon} size={18} />{t(item.title)}
            </NavLink>
          ))}
        </nav>
        <div className="admin-account">
          <div className="admin-profile">
            <span className="admin-avatar" role="img" aria-label={t('Ảnh đại diện {0}', [user?.displayName ?? 'Admin'])}>
              {(user?.displayName ?? 'Admin').trim().split(/\s+/).filter(Boolean).slice(0, 2).map(word => Array.from(word)[0]).join('').toLocaleUpperCase()}
            </span>
            <div className="admin-profile-info">
              <strong>{user?.displayName}</strong>
              <small>{user?.email}</small>
              <span className="admin-role"><ActionIcon name="checkCircle" size={14} />Admin</span>
            </div>
          </div>
          <ActionLink icon="book" variant="primary" className="admin-learning-switch" to="/dashboard">{t('Chuyển sang chế độ học')}</ActionLink>
          <ActionButton icon="logout" pending={busy} onClick={() => void logout()}>{t('Đăng xuất')}</ActionButton>
          {error && <p role="alert">{t(error)}</p>}
        </div>
      </aside>
      <div className="admin-content" inert={menu}>
        <header className="admin-header">
          <ActionButton ref={toggleRef} icon={menu ? 'close' : 'menu'} className="admin-menu-toggle" aria-expanded={menu} aria-controls="admin-navigation" onClick={() => setMenu(!menu)}>{t('Menu quản trị')}</ActionButton>
          <span className="admin-header-label">{t('Không gian quản trị')}</span>
          <MeaningLanguageSelect />
        </header>
        <Outlet />
        <footer className="admin-footer">OhlaJapa · {t('Quản trị hệ thống')}</footer>
      </div>
    </div>
  )
}

function ErrorBox({ error, retry }: { error?: string; retry: () => void }) {
  return error ? <div className="admin-error" role="alert"><p>{t(error)}</p><ActionButton icon="retry" onClick={retry}>{t('Thử lại')}</ActionButton></div> : null
}

function Heading({ title, description }: { title: string; description: string }) {
  return <header className="admin-page-heading"><span>OHLAJAPA · ADMIN</span><h1>{t(title)}</h1><p>{t(description)}</p></header>
}

export function AdminOverviewPage() {
  useUiLanguage()
  const { data, error, loading, reload } = useLearning<AdminOverview>('admin/overview')
  return (
    <main id="main-content" className="admin-page" aria-busy={loading}>
      <Heading title="Tổng quan" description="Theo dõi tài khoản, sử dụng AI và truy cập nhanh các công cụ quản trị." />
      {loading && <SkeletonDashboard stats={4} />}
      <ErrorBox error={error} retry={reload} />
      {data && (
        <div className="admin-stat-grid">
          {[{ label: 'Tổng tài khoản', value: data.totalUsers, icon: 'user' }, { label: 'Bị khóa quản trị', value: data.disabledUsers, icon: 'pause' }, { label: 'Email đã xác nhận', value: data.confirmedUsers, icon: 'mail' }, { label: 'Quản trị viên', value: data.admins, icon: 'settings' }].map(stat => (
            <article className="admin-card admin-stat" key={stat.label}>
              <ActionIcon name={stat.icon as ActionIconName} size={22} />
              <strong>{stat.value}</strong>
              <span>{t(stat.label)}</span>
            </article>
          ))}
        </div>
      )}
      <section className="admin-card">
        <h2>{t('Công cụ quản trị')}</h2>
        <div className="admin-shortcuts">
          {sections.filter(item => item.to !== '/admin').map(item => (
            <ActionLink key={item.to} icon={item.icon} to={item.to}>{t(item.title)}</ActionLink>
          ))}
        </div>
        <p className="admin-muted">{t('Đã kết nối thống kê sử dụng AI trực tiếp. Duyệt chất lượng Kanji giữ giới hạn kiểm thử hiện có.')}</p>
      </section>
    </main>
  )
}

function UserDetail({ id, onClose, saved }: { id: string; onClose: () => void; saved: () => void }) {
  useUiLanguage()
  const { user: currentUser, setUser } = useAuth()
  const { data, error, loading, reload, update } = useLearning<AdminUser>('admin/users/' + id)
  const [editing, setEditing] = useState(false), [name, setName] = useState(''), [busy, setBusy] = useState(false), [failure, setFailure] = useState('')

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (!data || busy) return
    setBusy(true); setFailure('')
    try {
      const updated = await renameUser(id, name, data.version)
      update(updated)
      if (currentUser?.id === updated.id) setUser({ ...currentUser, displayName: updated.displayName })
      setEditing(false); saved()
    } catch (e) { setFailure((e as Error).message) }
    finally { setBusy(false) }
  }

  return (
    <FlashcardModal title={t('Chi tiết tài khoản')} onClose={onClose} busy={busy}>
      {loading && <SkeletonRows rows={3} compact />}
      <ErrorBox error={error} retry={reload} />
      {data && (
        <div className="admin-user-detail">
          <dl>
            <dt>Email</dt><dd>{data.email}</dd>
            <dt>{t('Tên hiển thị')}</dt><dd>{data.displayName}</dd>
            <dt>{t('Quyền')}</dt><dd>{data.roles.join(', ') || 'User'}</dd>
            <dt>{t('Trạng thái')}</dt><dd>{t(data.isDisabled ? 'Bị khóa quản trị' : 'Hoạt động')}</dd>
            <dt>{t('Xác nhận email')}</dt><dd>{t(data.emailConfirmed ? 'Đã xác nhận' : 'Chưa xác nhận')}</dd>
            <dt>{t('Ngày tạo')}</dt><dd>{new Date(data.createdAt).toLocaleDateString()}</dd>
            {data.lockoutEnd && <><dt>{t('Khóa đăng nhập tạm đến')}</dt><dd>{new Date(data.lockoutEnd).toLocaleString()}</dd></>}
          </dl>
          {editing ? (
            <form onSubmit={e => void submit(e)}>
              <label>{t('Tên hiển thị')}<input required maxLength={80} value={name} onChange={e => setName(e.target.value)} disabled={busy} /></label>
              <div className="admin-actions">
                <ActionButton icon="save" variant="primary" pending={busy}>{t('Lưu')}</ActionButton>
                <ActionButton icon="close" type="button" disabled={busy} onClick={() => setEditing(false)}>{t('Hủy')}</ActionButton>
              </div>
            </form>
          ) : (
            <ActionButton icon="edit" onClick={() => { setName(data.displayName); setEditing(true) }}>{t('Sửa tên hiển thị')}</ActionButton>
          )}
          {failure && <div role="alert"><p>{t(failure)}</p><ActionButton icon="retry" onClick={() => { setFailure(''); setEditing(false); reload() }}>{t('Tải trạng thái mới')}</ActionButton></div>}
        </div>
      )}
    </FlashcardModal>
  )
}

export function AdminUsersPage() {
  useUiLanguage()
  const { user } = useAuth()
  const [term, setTerm] = useState(''), [query, setQuery] = useState(''), [status, setStatus] = useState(''), [page, setPage] = useState(1)
  const [selected, setSelected] = useState<string | null>(null), [target, setTarget] = useState<AdminUser | null>(null), [busy, setBusy] = useState(false), [failure, setFailure] = useState(''), [notice, setNotice] = useState('')
  const params = new URLSearchParams({ q: query, page: String(page), pageSize: '20' })
  if (status) params.set('disabled', status === 'disabled' ? 'true' : 'false')
  const { data, error, loading, refreshing, reload } = useLearning<AdminUserPage>('admin/users?' + params)

  async function changeStatus() {
    if (!target || busy) return
    setBusy(true); setFailure('')
    try { await setUserStatus(target); setTarget(null); setNotice('Đã cập nhật trạng thái tài khoản.'); reload() }
    catch (e) { setFailure((e as Error).message) }
    finally { setBusy(false) }
  }

  return (
    <main id="main-content" className="admin-page" aria-busy={loading || refreshing}>
      <Heading title="Người dùng" description="Tìm tài khoản, cập nhật tên hiển thị và quản lý quyền truy cập." />
      <form className="admin-card admin-filters" onSubmit={e => { e.preventDefault(); setQuery(term.trim()); setPage(1) }}>
        <label>{t('Tìm theo email hoặc tên')}<input type="search" maxLength={100} value={term} onChange={e => setTerm(e.target.value)} /></label>
        <ActionButton icon="search" variant="primary" type="submit">{t('Tìm kiếm')}</ActionButton>
        <label>{t('Trạng thái')}<FilterSelect value={status} onChange={e => { setStatus(e.target.value); setPage(1) }}><option value="">{t('Mọi trạng thái')}</option><option value="active">{t('Hoạt động')}</option><option value="disabled">{t('Bị khóa quản trị')}</option></FilterSelect></label>
      </form>
      {notice && <p role="status">{t(notice)}</p>}
      {loading && <SkeletonTable rows={6} />}
      <ErrorBox error={error} retry={reload} />
      {data && (
        <section className="admin-card admin-users">
          <div className="admin-table-heading"><h2>{t('Danh sách tài khoản')}</h2><span>{t('{0} tài khoản', [data.total])}</span></div>
          {!data.items.length ? <p className="admin-empty">{t('Không có tài khoản phù hợp. Hãy thay đổi bộ lọc.')}</p> : (
            <div className="admin-table-wrap">
              <table>
                <thead><tr><th>{t('Tài khoản')}</th><th>{t('Quyền')}</th><th>{t('Trạng thái')}</th><th>{t('Ngày tạo')}</th><th>{t('Thao tác')}</th></tr></thead>
                <tbody>
                  {data.items.map(item => (
                    <tr key={item.id}>
                      <td data-label={t('Tài khoản')}><strong>{item.displayName}</strong><small>{item.email}</small>{!item.emailConfirmed && <small>{t('Chưa xác nhận email')}</small>}</td>
                      <td data-label={t('Quyền')}>{item.roles.join(', ') || 'User'}</td>
                      <td data-label={t('Trạng thái')}><span className={'admin-status ' + (item.isDisabled ? 'is-disabled' : '')}>{t(item.isDisabled ? 'Bị khóa quản trị' : 'Hoạt động')}</span></td>
                      <td data-label={t('Ngày tạo')}>{new Date(item.createdAt).toLocaleDateString()}</td>
                      <td data-label={t('Thao tác')}>
                        <div className="admin-actions">
                          <ActionButton icon="user" onClick={() => setSelected(item.id)}>{t('Chi tiết')}</ActionButton>
                          <ActionButton icon={item.isDisabled ? 'play' : 'pause'} disabled={item.id === user?.id || item.roles.includes('Admin')} title={item.roles.includes('Admin') ? t('Không khóa tài khoản Admin tại đây.') : undefined} onClick={() => { setFailure(''); setTarget(item) }}>{t(item.isDisabled ? 'Mở khóa' : 'Khóa')}</ActionButton>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          {data.total > 20 && (
            <nav className="admin-actions admin-pagination" aria-label={t('Phân trang người dùng')}>
              <ActionButton icon="back" disabled={page === 1 || refreshing} onClick={() => setPage(x => x - 1)}>{t('Trước')}</ActionButton>
              <span>{page} / {Math.ceil(data.total / 20)}</span>
              <ActionButton icon="next" disabled={page * 20 >= data.total || refreshing} onClick={() => setPage(x => x + 1)}>{t('Tiếp')}</ActionButton>
            </nav>
          )}
        </section>
      )}
      {selected && <UserDetail id={selected} onClose={() => setSelected(null)} saved={reload} />}
      {target && (
        <FlashcardModal title={t(target.isDisabled ? 'Mở khóa tài khoản' : 'Khóa tài khoản')} busy={busy} alert onClose={() => setTarget(null)}>
          <div className="admin-user-detail">
            <p>{target.email}</p>
            <p>{t(target.isDisabled ? 'Tài khoản sẽ được phép đăng nhập trở lại.' : 'Tài khoản sẽ bị chặn đăng nhập và các phiên hiện tại mất quyền truy cập.')}</p>
            {failure && <div role="alert"><p>{t(failure)}</p><ActionButton icon="retry" onClick={() => { setTarget(null); reload() }}>{t('Tải trạng thái mới')}</ActionButton></div>}
            <div className="admin-actions">
              <ActionButton icon={target.isDisabled ? 'play' : 'pause'} variant="primary" pending={busy} onClick={() => void changeStatus()}>{t('Xác nhận')}</ActionButton>
              <ActionButton icon="close" disabled={busy} onClick={() => setTarget(null)}>{t('Hủy')}</ActionButton>
            </div>
          </div>
        </FlashcardModal>
      )}
    </main>
  )
}

export function AdminAiPage() {
  useUiLanguage()
  const [model, setModel] = useState(''), [range, setRange] = useState('month'), [usageModel, setUsageModel] = useState('')
  return (
    <main id="main-content" className="admin-page">
      <Heading title="AI & Usage" description="Chuẩn bị cấu hình model và theo dõi mức sử dụng AI." />
      <div className="admin-info" role="status"><ActionIcon name="hint" /><p>{t('Giao diện trước · Chưa kết nối cấu hình hoặc thu thập token. Không ảnh hưởng worker đang chạy.')}</p></div>
      <section className="admin-card">
        <h2>{t('Model AI')}</h2>
        <div className="admin-ai-fields">
          <label>{t('Nhà cung cấp')}<FilterSelect disabled value="gemini"><option value="gemini">Gemini</option></FilterSelect></label>
          <label>{t('Mã model dự kiến')}<input value={model} onChange={e => setModel(e.target.value)} placeholder={t('Nhập mã model để xem trước')} /></label>
          <ActionButton icon="save" disabled title={t('Chưa kết nối cấu hình')}>{t('Áp dụng model')}</ActionButton>
        </div>
        <p className="admin-muted">{t('Chưa kết nối cấu hình. Nội dung nhập chỉ tồn tại trên giao diện, không được lưu.')}</p>
      </section>
      <section className="admin-card">
        <div className="admin-table-heading"><h2>{t('Sử dụng token')}</h2><label>{t('Thời gian')}<FilterSelect value={range} onChange={e => setRange(e.target.value)}><option value="today">{t('Hôm nay')}</option><option value="week">{t('7 ngày')}</option><option value="month">{t('30 ngày')}</option></FilterSelect></label></div>
        <div className="admin-stat-grid">{['Token đầu vào', 'Token đầu ra', 'Tổng token', 'Số request'].map(label => <article key={label} className="admin-stat"><ActionIcon name="clock" /><span>{t(label)}</span><strong className="admin-unavailable">{t('Chưa thu thập')}</strong></article>)}</div>
        <div className="admin-table-heading"><h3>{t('Lịch sử gọi AI')}</h3><label>{t('Lọc model')}<input value={usageModel} onChange={e => setUsageModel(e.target.value)} placeholder={t('Mọi model')} /></label></div>
        <div className="admin-table-wrap"><table className="admin-usage-table"><thead><tr>{['Thời gian', 'Model', 'Số request', 'Token đầu vào', 'Token đầu ra', 'Tổng token'].map(label => <th key={label}>{t(label)}</th>)}</tr></thead><tbody><tr><td colSpan={6} className="admin-empty">{t('Chưa có nguồn dữ liệu usage. Những lần gọi AI cũ chưa ghi token sẽ không được tự dựng lại.')}</td></tr></tbody></table></div>
      </section>
    </main>
  )
}

interface TranslationItem { auditId: number; entityType: string; entityId: number; dictionaryId: number | null; title: string; reading: string; senseOrder: number; aiQualityStatus: string; model: string; completedAt: string | null }
interface TranslationPage { items: TranslationItem[]; total: number; nextAfter: number | null }
interface TranslationDetail { item: TranslationItem; english: string[]; currentVietnamese: string[]; translatedVietnamese: string[]; translationReadable: boolean; hasQualityEvidence: boolean }

function TranslationDetails({ id, onClose }: { id: number; onClose: () => void }) {
  useUiLanguage()
  const { data, error, loading, reload } = useLearning<TranslationDetail>('admin/translation-queue/' + id)
  return (
    <FlashcardModal title={t('Bản dịch AI')} onClose={onClose}>
      {loading && <SkeletonRows rows={3} compact />}
      <ErrorBox error={error} retry={reload} />
      {data && (
        <div className="admin-user-detail">
          <h2 lang="ja">{data.item.title}</h2>
          <p lang="ja">{data.item.reading}</p>
          <p>{t(data.item.aiQualityStatus === 'NotReviewed' ? 'Chưa kiểm tra chất lượng AI' : 'Đã có trạng thái kiểm tra AI')}: {data.item.aiQualityStatus}</p>
          <div className="translation-meaning-columns">
            <section><h3>{t('Nghĩa tiếng Anh')}</h3>{data.english.map((text, i) => <p key={i}>{text}</p>)}</section>
            <section><h3>{t('Bản dịch AI đã lưu')}</h3>{data.translationReadable ? data.translatedVietnamese.map((text, i) => <p key={i}>{text}</p>) : <p role="alert">{t('Không đọc được nội dung bản dịch trong audit.')}</p>}</section>
          </div>
          <details><summary>{t('Nghĩa tiếng Việt hiện trong từ điển')}</summary>{data.currentVietnamese.map((text, i) => <p key={i}>{text}</p>)}</details>
          <p className="admin-muted">{t('Danh sách này chỉ để kiểm tra nội dung đã dịch. Không tự đánh dấu chất lượng đạt hoặc ghi quyết định duyệt.')}</p>
          <div className="admin-actions">
            {data.item.dictionaryId && <ActionLink icon="book" to={data.item.entityType === 'Kanji' ? '/kanji/' + encodeURIComponent(data.item.title) : '/dictionary/' + data.item.dictionaryId}>{t('Mở từ điển')}</ActionLink>}
            {data.item.entityType === 'Kanji' && data.hasQualityEvidence && <ActionLink icon="checkCircle" to="/admin/kanji-quality-reviews">{t('Mở quy trình duyệt AI Kanji')}</ActionLink>}
          </div>
        </div>
      )}
    </FlashcardModal>
  )
}

export function AdminTranslationReviewPage() {
  useUiLanguage()
  const [type, setType] = useState('Kanji'), [cursors, setCursors] = useState([0]), [selected, setSelected] = useState<number | null>(null)
  const { data, error, loading, refreshing, reload } = useLearning<TranslationPage>('admin/translation-queue?type=' + type + '&after=' + cursors[cursors.length - 1] + '&limit=25')
  return (
    <main id="main-content" className="admin-page" aria-busy={loading || refreshing}>
      <Heading title="Bản dịch AI" description="Bản dịch đã hoàn tất, đang chờ kiểm tra nội dung." />
      <div className="admin-actions" aria-label={t('Loại bản dịch')}>
        {[['Kanji', 'Kanji'], ['VocabularySense', 'Từ vựng']].map(([value, label]) => (
          <ActionButton key={value} icon="book" aria-pressed={type === value} variant={type === value ? 'primary' : 'secondary'} onClick={() => { setType(value); setCursors([0]); setSelected(null) }}>{t(label)}</ActionButton>
        ))}
      </div>
      <div className="admin-info"><ActionIcon name="info" size={18} /><p>{t('Worker dịch và bước kiểm tra chất lượng AI là hai bước riêng. NotReviewed không có nghĩa là chưa dịch. Dữ liệu JLPT không nằm trong danh sách này.')}</p></div>
      {loading && <SkeletonTable rows={6} />}
      <ErrorBox error={error} retry={reload} />
      {data && (
        <section className="admin-card admin-users">
          <div className="admin-table-heading"><h2>{t('Chờ kiểm tra')}</h2><span>{t('{0} bản ghi', [data.total.toLocaleString()])}</span></div>
          {!data.items.length ? <p className="admin-empty">{t('Chưa có bản dịch phù hợp đang chờ kiểm tra.')}</p> : (
            <div className="admin-table-wrap">
              <table>
                <thead><tr><th>{t('Mục từ')}</th><th>{t('Chất lượng AI')}</th><th>Model</th><th>{t('Thao tác')}</th></tr></thead>
                <tbody>
                  {data.items.map(item => (
                    <tr key={item.auditId}>
                      <td data-label={t('Mục từ')}><strong lang="ja">{item.title}</strong><small>{item.reading}</small>{item.entityType === 'VocabularySense' && <small>Sense #{item.entityId} · {t('Nghĩa số {0}', [item.senseOrder])}</small>}</td>
                      <td data-label={t('Chất lượng AI')}>{t(item.aiQualityStatus === 'NotReviewed' ? 'Chưa kiểm tra chất lượng AI' : 'Đã có trạng thái kiểm tra AI')}<small>{item.aiQualityStatus}</small></td>
                      <td data-label="Model">{item.model || '—'}</td>
                      <td data-label={t('Thao tác')}><ActionButton icon="eye" onClick={() => setSelected(item.auditId)}>{t('Xem bản dịch')}</ActionButton></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <nav className="admin-actions admin-pagination">
            <ActionButton icon="back" disabled={cursors.length === 1 || refreshing} onClick={() => setCursors(x => x.slice(0, -1))}>{t('Trước')}</ActionButton>
            <span>{cursors.length} / {Math.max(1, Math.ceil(data.total / 25))}</span>
            <ActionButton icon="next" disabled={data.nextAfter === null || refreshing} onClick={() => setCursors(x => [...x, data.nextAfter!])}>{t('Tiếp')}</ActionButton>
          </nav>
        </section>
      )}
      <div className="admin-actions"><ActionLink icon="checkCircle" to="/admin/kanji-quality-reviews">{t('Mở quy trình duyệt AI Kanji')}</ActionLink></div>
      {selected !== null && <TranslationDetails key={selected} id={selected} onClose={() => setSelected(null)} />}
    </main>
  )
}
