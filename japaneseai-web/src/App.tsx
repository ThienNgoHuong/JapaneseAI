import { Navigate, Route, Routes } from 'react-router-dom'
import DictionaryPage from './pages/DictionaryPage'
import VocabularyDetailPage from './pages/VocabularyDetailPage'
import './App.css'

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<Navigate to="/dictionary" replace />} />
      <Route path="/dictionary" element={<DictionaryPage />} />
      <Route path="/dictionary/:id" element={<VocabularyDetailPage />} />
      <Route path="*" element={<Navigate to="/dictionary" replace />} />
    </Routes>
  )
}