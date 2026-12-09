import { ActionLink } from './ActionButton'
import { translate as t, useUiLanguage } from '../i18n/language'
import { MeaningLanguageSelect } from './MeaningLanguage'
import { useAuth } from './AuthContext'
import { DEFAULT_READING_SOURCE, READING_SOURCE_OPTIONS } from '../api/readingApi'
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Link, useLocation } from 'react-router-dom'

const sections = [
  { label: 'Góc học tập', path: '/dashboard', icon: 'dashboard' },
  { label: 'Search', path: '/dictionary', icon: 'search' },
  { label: 'Japanese Scripts', path: '/scripts', icon: 'scripts' },
  { label: 'Grammars', path: '/grammars', icon: 'grammar' },
  { label: 'JLPT Dokkai AI', path: '/readings/jlpt', icon: 'dokkai' },
  { label: 'Readings', path: '/readings', icon: 'reading' },
  { label: 'Flashcards', path: '/flashcards', icon: 'cards' },
  { label: 'Sổ từ của tôi', path: '/notebook', icon: 'notebook' },
  { label: 'Quiz', path: '/quiz', icon: 'quiz' },
] as const

function Icon({ name }: { name: string }) {
  useUiLanguage();

  const paths: Record<string, ReactNode> = {
    dashboard: <><path d="M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z"/></>,
    notebook: <><path d="M5 3h14v18l-7-4-7 4z"/></>,
    search: <><circle cx="10.8" cy="10.8" r="6.8" /><path d="m16 16 4.2 4.2" /></>,
    scripts: <text x="12" y="18" textAnchor="middle" fontSize="19" fill="currentColor" stroke="none">あ</text>,
    grammar: <><path d="M4 4.5h6a3 3 0 0 1 3 3V21a4.5 4.5 0 0 0-4-2H4zM13 7a3 3 0 0 1 3-2.5h4V19h-4a4 4 0 0 0-3 2" /><path d="M7 9h3M7 12h3M16 9h1M16 12h1" /></>,
    dokkai: <><path d="M4 4h6l2 2 2-2h6v15h-6l-2 2-2-2H4zM12 6v15M19 2v5M16.5 4.5h5"/></>,
    reading: <><rect x="4" y="3" width="16" height="18" rx="2.5" /><path d="M8 8h8M8 12h8M8 16h5" /></>,
    cards: <><path d="m5 4 13 2a2 2 0 0 1 1.7 2.3l-1.5 10" /><rect x="3" y="7" width="14" height="14" rx="2" /><path d="m10 10-2.5 4h3L9 18" /></>,
    quiz: <><path d="M9 3h6v4H9zM9 5H6a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-3" /><path d="m8 14 3 3 5-6" /></>,
    menu: <path d="M4 6h16M4 12h16M4 18h16" />,
    close: <path d="m6 6 12 12M6 18 18 6" />,
  }
  return <svg width="21" height="21" viewBox="0 0 24 24" fill="none" stroke="currentColor"
    strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" focusable="false">
    {paths[name]}
  </svg>
}

export default function AppShell({ children }: { children: ReactNode }) {
  useUiLanguage();

  const {user,signOut}=useAuth()
  const [logoutError,setLogoutError]=useState('')
  const [loggingOut,setLoggingOut]=useState(false)
  async function endSession(){if(loggingOut)return;setLoggingOut(true);setLogoutError('');try{await signOut()}catch{setLogoutError(t('Chưa đăng xuất được. Hãy thử lại.'))}finally{setLoggingOut(false)}}
  const initials=(user?.displayName??'G').trim().split(/\s+/).slice(0,2).map(word=>word[0]).join('').toUpperCase()

  const { pathname, search } = useLocation()
  const [menuOpen, setMenuOpen] = useState(false)
  const isScripts = pathname === '/scripts' || pathname.startsWith('/scripts/')
  const [scriptsExpanded, setScriptsExpanded] = useState<boolean | null>(null)
  const scriptsOpen = scriptsExpanded ?? isScripts
  const scriptItems = ['hiragana', 'katakana', 'kanji']
  const isReading = (pathname === '/readings' || pathname.startsWith('/readings/')) && !pathname.startsWith('/readings/jlpt')
  const [readingExpanded, setReadingExpanded] = useState<boolean | null>(null)
  const readingOpen = readingExpanded ?? isReading
  const sourceParam = new URLSearchParams(search).get('source')
  const readingSource = READING_SOURCE_OPTIONS.some(s => s.key === sourceParam) ? sourceParam : pathname === '/readings' ? DEFAULT_READING_SOURCE : ''
  const readingItems = READING_SOURCE_OPTIONS.map(s => ({ label: s.name, source: s.key }))
  const sidebarRef = useRef<HTMLElement>(null)
  const menuToggleRef = useRef<HTMLButtonElement>(null)
  const isSearch = pathname.startsWith('/dictionary') || pathname.startsWith('/kanji')
  const currentSection = sections.find(item => item.path === '/dictionary'
    ? isSearch : (pathname === item.path || pathname.startsWith(item.path + '/')))?.label ?? (pathname.startsWith('/admin') ? t('Quản trị') : t('Search'))

  useEffect(() => {
    if (!menuOpen) return
    const toggle = menuToggleRef.current
    const previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    const focusable = () => Array.from(sidebarRef.current?.querySelectorAll<HTMLElement>('a[href], button') ?? [])
    sidebarRef.current?.querySelector<HTMLButtonElement>('.sidebar-close')?.focus()
    function keydown(event: KeyboardEvent) {
      if (event.key === 'Escape') setMenuOpen(false)
      if (event.key !== 'Tab') return
      const elements = focusable()
      const first = elements[0], last = elements[elements.length - 1]
      if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last?.focus() }
      if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first?.focus() }
    }
    function resize() { if (window.innerWidth > 1024) setMenuOpen(false) }
    document.addEventListener('keydown', keydown)
    window.addEventListener('resize', resize)
    return () => {
      document.body.style.overflow = previousOverflow
      document.removeEventListener('keydown', keydown)
      window.removeEventListener('resize', resize)
      toggle?.focus()
    }
  }, [menuOpen])

  return <div className="app-shell">
    <a className="skip-link" href="#main-content">{t("Đến nội dung chính")}</a>
    {menuOpen && <button className="sidebar-backdrop" aria-label={t("Đóng nền menu")} onClick={() => setMenuOpen(false)} tabIndex={-1} />}
    <aside ref={sidebarRef} id="app-sidebar" className={`app-sidebar${menuOpen ? ' is-open' : ''}`}
      role={menuOpen ? 'dialog' : undefined} aria-modal={menuOpen || undefined} aria-label={t("Menu điều hướng")}>
      <div className="sidebar-brand-row">
        <Link className="site-brand" to="/dashboard" aria-label={t("OhlaJapa — Trang chủ")} onClick={() => setMenuOpen(false)}>
          <span className="brand-mark" lang="ja" aria-hidden="true">あ</span>
          <span>OhlaJapa<span className="brand-subtitle">{t("Học tiếng Nhật mỗi ngày")}</span></span>
        </Link>
        <button className="sidebar-close" aria-label={t("Đóng menu")} onClick={() => setMenuOpen(false)}><Icon name="close" /></button>
      </div>
      <nav className="sidebar-nav" aria-label={t("Điều hướng chính")}>
        <p className="sidebar-nav-label">{t("Khám phá")}</p>
        {sections.map(item => {
          const active = item.path === '/readings' ? isReading : item.path === '/dictionary' ? isSearch : (pathname === item.path || pathname.startsWith(item.path + '/'))
          if (item.path === '/scripts') return <div key={item.path} className="sidebar-reading-group">
            <div className={`sidebar-reading-row${active ? ' is-active' : ''}`}>
              <Link to="/scripts/hiragana" className={`sidebar-link${active ? ' is-active' : ''}`}
                aria-current={active ? 'page' : undefined} onClick={() => { setScriptsExpanded(true); setMenuOpen(false) }}>
                <Icon name={item.icon} /><span>{t(item.label)}</span>
              </Link>
              <button className="sidebar-expand" aria-label={t("Các hệ chữ Nhật")} aria-expanded={scriptsOpen} aria-controls="scripts-submenu" onClick={() => setScriptsExpanded(!scriptsOpen)}>
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" aria-hidden="true"><path d="m6 9 6 6 6-6" /></svg>
              </button>
            </div>
            {scriptsOpen && <ul id="scripts-submenu" className="sidebar-submenu" aria-label={t("Các hệ chữ Nhật")}>
              {scriptItems.map(script => <li key={script}><Link to={`/scripts/${script}`} aria-current={pathname === `/scripts/${script}` ? 'page' : undefined} onClick={() => setMenuOpen(false)}>{script[0].toUpperCase() + script.slice(1)}</Link></li>)}
            </ul>}
          </div>
          if (item.path === '/readings') return <div key={item.path} className="sidebar-reading-group">
            <div className={`sidebar-reading-row${active ? ' is-active' : ''}`}>
              <Link to={`/readings?source=${DEFAULT_READING_SOURCE}`} className={`sidebar-link${active ? ' is-active' : ''}`}
                aria-current={active ? 'page' : undefined} onClick={() => { setReadingExpanded(true); setMenuOpen(false) }}>
                <Icon name={item.icon} /><span>{t(item.label)}</span>
              </Link>
              <button className="sidebar-expand" aria-label={t("Nguồn bài đọc")} aria-expanded={readingOpen}
                aria-controls="reading-submenu" onClick={() => setReadingExpanded(!readingOpen)}>
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" aria-hidden="true"><path d="m6 9 6 6 6-6" /></svg>
              </button>
            </div>
            {readingOpen && <ul id="reading-submenu" className="sidebar-submenu" aria-label={t("Các nguồn bài đọc")}>
              <li><Link to="/readings/mine" aria-current={pathname==='/readings/mine'?'page':undefined} onClick={()=>setMenuOpen(false)}>{t('Bài đọc của tôi')}</Link></li>
              {readingItems.map(child => {
                const selected = isReading && readingSource === child.source
                return <li key={child.source}><Link to={`/readings?source=${child.source}`}
                  aria-current={selected ? 'page' : undefined} onClick={() => setMenuOpen(false)}>{t(child.label)}</Link></li>
              })}
            </ul>}
          </div>
          return <Link key={item.path} to={item.path} className={`sidebar-link${active ? ' is-active' : ''}`}
            aria-current={active ? 'page' : undefined} onClick={() => setMenuOpen(false)}>
            <Icon name={item.icon} /><span>{t(item.label)}</span>
          </Link>
        })}
      </nav>
      <div className="sidebar-bottom">
        <Link className="sidebar-study card" to="/scripts/hiragana" onClick={() => setMenuOpen(false)} aria-label={t("Mở bảng chữ cái")}>
          <img src="/study-neko.svg" alt="" width="150" height="112" aria-hidden="true" />
          <span>{t("Bắt đầu từ bảng chữ")} <span aria-hidden="true">↗</span></span>
          <small lang="ja">ひとつずつ、覚えよう。</small>
        </Link>
        <div className="sidebar-user" aria-label={t("Tài khoản đang đăng nhập")}>
          <span className="user-avatar" role="img" aria-label={t("Ảnh đại diện {0}", [user?.displayName??t("Khách")])}>{initials}</span>
          <span className="user-details"><strong>{user?.displayName??t("Khách")}</strong><span>{!user?t("Luyện thử"):user.roles.includes('Admin')?t('Admin'):t('Học viên')}</span></span>
        </div>
        {user?.roles.includes('Admin')&&<ActionLink icon="settings" variant="primary" className="sidebar-admin sidebar-admin-switch" to="/admin">{t("Chuyển sang chế độ Admin")}</ActionLink>}
        {user?<button className="sidebar-logout" disabled={loggingOut} onClick={()=>void endSession()}><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M9 5H5v14h4M14 8l4 4-4 4M9 12h9"/></svg>{loggingOut?t('Đang đăng xuất…'):t('Đăng xuất')}</button>:<ActionLink icon="login" className="sidebar-logout" to="/login">{t("Đăng nhập")}</ActionLink>}{logoutError&&<p className="sidebar-session-error" role="alert">{t(logoutError)}</p>}
        <p className="sidebar-note">{t("Mỗi ngày, thêm một điều mới.")}</p>
      </div>
    </aside>
    <div className="app-main" inert={menuOpen}>
      <header className="site-header">
        <div className="site-header-inner">
          <div className="header-location">
            <button ref={menuToggleRef} className="sidebar-toggle" aria-label={t("Mở menu")} aria-controls="app-sidebar" aria-expanded={menuOpen}
              onClick={() => setMenuOpen(true)}><Icon name="menu" /></button>
            <div><span className="header-eyebrow">{t("Không gian học tập")}</span><span className="header-section" title={t(currentSection)}>{t(currentSection)}</span></div>
          </div>
          <div className="header-message"><span className="header-japanese" lang="ja">一歩ずつ</span><span>{t("Mỗi ngày một bước tiến")}</span></div><MeaningLanguageSelect />
        </div>
      </header>
      <div className="app-content">{children}</div>
      <footer className="site-footer">
        <div className="site-footer-inner">
          <div className="footer-identity"><Link className="footer-brand" to="/dictionary">OhlaJapa<span className="footer-brand-dot">.</span></Link>
            <span className="footer-description">{t("Từ điển · Ngữ pháp · Luyện đọc")}</span></div>
          <span className="footer-copyright">© {new Date().getFullYear()} OhlaJapa</span>
        </div>
      </footer>
    </div>
  </div>
}
