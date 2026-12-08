import { MeaningLanguageProvider } from './components/MeaningLanguage'
import { Navigate, Outlet, Route, Routes } from 'react-router-dom'
import DictionaryPage from './pages/DIctionaryPage'
import VocabularyDetailPage from './pages/VocabularyDetailPage'
import KanjiPage from './pages/KanjiPage'
import KanjiDetailPage from './pages/KanjiDetailPage'
import KanjiReviewAdminPage from './pages/KanjiReviewAdminPage'
import DictionaryLayout from './components/DictionaryLayout'
import AppShell from './components/AppShell'
import EmptySectionPage from './pages/EmptySectionPage'
import { GrammarListPage, GrammarDetailPage } from './pages/GrammarPages'
import { ReadingListPage, ReadingDetailPage } from './pages/ReadingPages'
import ScriptsPage from './pages/ScriptsPages'
import FlashcardProvider from './components/FlashcardComposer'
import { FlashcardDecksPage, FlashcardDeckPage, FlashcardStudyPage } from './pages/FlashcardPages'
import { AuthProvider, RequireAuth, RequireAdmin, useAuth } from './components/AuthContext'
import AuthPages from './pages/AuthPages'
import './App.css'
import './components/AppShell.css'
import './JapaneseTheme.css'
import './styles/application.css'
import './styles/details.css'

export default function App() {
  return <MeaningLanguageProvider><AuthProvider><Routes>
      {['login','signup','check-email','confirm-email','forgot-password','reset-password'].map(path=><Route key={path} path={'/'+path} element={<AuthPages/>}/>)}
      <Route element={<RequireAuth/>}><Route element={<LearningLayout/>}>
      <Route path="/" element={<Navigate to="/dictionary" replace />} />
      <Route element={<DictionaryLayout />}>
        <Route path="/dictionary" element={<DictionaryPage />} />
        <Route path="/dictionary/:id" element={<VocabularyDetailPage />} />
        <Route path="/kanji" element={<KanjiPage />} />
        <Route path="/kanji/:literal" element={<KanjiDetailPage />} />
      </Route>
      <Route path="/scripts" element={<Navigate to="/scripts/hiragana" replace />} />
      <Route path="/scripts/:script" element={<ScriptsPage />} />
      <Route path="/grammars" element={<GrammarListPage />} />
      <Route path="/grammars/:id" element={<GrammarDetailPage />} />
      <Route path="/readings" element={<ReadingListPage />} />
      <Route path="/readings/:id" element={<ReadingDetailPage />} />
      <Route path="/flashcards" element={<FlashcardDecksPage />} />
      <Route path="/flashcards/:id" element={<FlashcardDeckPage />} />
      <Route path="/flashcards/:id/study" element={<FlashcardStudyPage />} />
      <Route path="/quiz" element={<EmptySectionPage title="Quiz" />} />
      <Route element={<RequireAdmin/>}><Route path="/admin/kanji-reviews" element={<KanjiReviewAdminPage />} /></Route>
      <Route path="*" element={<Navigate to="/dictionary" replace />} />
      </Route></Route>
    </Routes></AuthProvider></MeaningLanguageProvider>
}

function LearningLayout(){const {user}=useAuth();return <FlashcardProvider key={user!.id}><AppShell><Outlet/></AppShell></FlashcardProvider>}
