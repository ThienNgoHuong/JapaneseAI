import { Navigate, Route, Routes } from 'react-router-dom'
import DictionaryPage from './pages/DIctionaryPage'
import VocabularyDetailPage from './pages/VocabularyDetailPage'
import KanjiPage from './pages/KanjiPage'
import KanjiDetailPage from './pages/KanjiDetailPage'
import './App.css'

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<Navigate to="/dictionary" replace />} />
      <Route path="/dictionary" element={<DictionaryPage />} />
      <Route path="/dictionary/:id" element={<VocabularyDetailPage />} />
      <Route path="*" element={<Navigate to="/dictionary" replace />} />
      <Route path="/kanji" element={<KanjiPage />} />
      <Route path="/kanji/:literal" element={<KanjiDetailPage />} />
    </Routes>
  )
}