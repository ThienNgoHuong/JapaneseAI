import { Link, Navigate, Route, Routes } from 'react-router-dom'
import DictionaryPage from './pages/DIctionaryPage'
import VocabularyDetailPage from './pages/VocabularyDetailPage'
import KanjiPage from './pages/KanjiPage'
import KanjiDetailPage from './pages/KanjiDetailPage'
import KanjiReviewAdminPage from './pages/KanjiReviewAdminPage'
import './App.css'
import DictionaryLayout from './components/DictionaryLayout'

export default function App() {
  return (
    <div className="app-shell">
      <a className="skip-link" href="#main-content">Đến nội dung chính</a>
      <header className="site-header">
        <div className="site-header-inner">
          <Link className="site-brand" to="/dictionary" aria-label="OhlaJapa — Trang chủ">
            <span className="brand-mark" lang="ja" aria-hidden="true">あ</span>
            <span>OhlaJapa</span>
          </Link>
          <span className="site-tagline">Từ điển tiếng Nhật</span>
        </div>
      </header>
      <div className="app-content">

        <Routes>
          <Route path="/" element={<Navigate to="/dictionary" replace />} />

          <Route element={<DictionaryLayout />}>
            <Route path="/dictionary" element={<DictionaryPage />} />
            <Route path="/dictionary/:id" element={<VocabularyDetailPage />} />
            <Route path="/kanji" element={<KanjiPage />} />
            <Route path="/kanji/:literal" element={<KanjiDetailPage />} />
          </Route>

          <Route path="/admin/kanji-reviews" element={<KanjiReviewAdminPage />} />
          <Route path="*" element={<Navigate to="/dictionary" replace />} />
        </Routes>

      </div>
      <footer className="site-footer">
        <div className="site-footer-inner">
          <div>
            <Link className="footer-brand" to="/dictionary">OhlaJapa</Link>
            <span className="footer-description">Cùng bạn học tiếng Nhật mỗi ngày.</span>
          </div>
          <span>© {new Date().getFullYear()} OhlaJapa</span>
        </div>
      </footer>
    </div>
  )
}
