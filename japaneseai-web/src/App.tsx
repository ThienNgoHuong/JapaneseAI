import { MeaningLanguageProvider } from './components/MeaningLanguage'
import { Navigate, Outlet, Route, Routes } from 'react-router-dom'
import DictionaryPage from './pages/DIctionaryPage'
import VocabularyDetailPage from './pages/VocabularyDetailPage'
import KanjiPage from './pages/KanjiPage'
import KanjiDetailPage from './pages/KanjiDetailPage'
import { lazy, Suspense } from 'react'
import LoadingSpinner from './components/LoadingSpinner'
const AdminLayout = lazy(() => import('./pages/AdminPages').then(m => ({ default: m.AdminLayout })))
const AdminOverviewPage = lazy(() => import('./pages/AdminPages').then(m => ({ default: m.AdminOverviewPage })))
const AdminUsersPage = lazy(() => import('./pages/AdminPages').then(m => ({ default: m.AdminUsersPage })))
const AdminTranslationReviewPage = lazy(() => import('./pages/AdminPages').then(m => ({ default: m.AdminTranslationReviewPage })))
const KanjiReviewAdminPage = lazy(() => import('./pages/KanjiReviewAdminPage'))
import DictionaryLayout from './components/DictionaryLayout'
import AppShell from './components/AppShell'
import NotebookProvider from './components/NotebookComposer'
import { DashboardPage, NotebookPage, MyReadingsPage, SrsReviewPage, QuizSetupPage, QuizSessionPage } from './pages/LearningPages'
import { GrammarListPage, GrammarDetailPage } from './pages/GrammarPages'
import { ReadingListPage, ReadingDetailPage } from './pages/ReadingPages'
import ScriptsPage from './pages/ScriptsPages'
import FlashcardProvider from './components/FlashcardComposer'
import { FlashcardDecksPage, FlashcardDeckPage, FlashcardStudyPage } from './pages/FlashcardPages'
import { AuthProvider, RequireAuth, RequireAdmin, useAuth } from './components/AuthContext'
import AuthPages from './pages/AuthPages'
const DokkaiLibraryPage = lazy(() => import('./pages/DokkaiPages').then(m => ({ default: m.DokkaiLibraryPage })))
const DokkaiAttemptPage = lazy(() => import('./pages/DokkaiPages').then(m => ({ default: m.DokkaiAttemptPage })))
const AdminAiUsagePage = lazy(() => import('./pages/AiUsagePage'))
const AdminDokkaiPage = lazy(() => import('./pages/DokkaiPages').then(m => ({ default: m.AdminDokkaiPage })))
import './App.css'
import './components/AppShell.css'
import './JapaneseTheme.css'
import './styles/application.css'
import './styles/details.css'
import './styles/practice.css'

export default function App() {
  return <MeaningLanguageProvider><AuthProvider><Suspense fallback={<LoadingSpinner variant="page" />}><Routes>
      {['login','signup','check-email','confirm-email','email-confirmed','forgot-password','reset-password'].map(path=><Route key={path} path={'/'+path} element={<AuthPages/>}/>)}
      <Route element={<PublicScriptsLayout/>}><Route path="/scripts" element={<Navigate to="/scripts/hiragana" replace />}/><Route path="/scripts/:script" element={<ScriptsPage/>}/></Route>
      <Route element={<RequireAuth/>}><Route element={<RequireAdmin/>}><Route path="/admin" element={<AdminLayout/>}><Route index element={<AdminOverviewPage/>}/><Route path="users" element={<AdminUsersPage/>}/><Route path="kanji-reviews" element={<AdminTranslationReviewPage/>}/><Route path="kanji-quality-reviews" element={<KanjiReviewAdminPage/>}/><Route path="ai" element={<AdminAiUsagePage/>}/><Route path="dokkai" element={<AdminDokkaiPage/>}/></Route></Route></Route>
      <Route element={<RequireAuth/>}><Route element={<LearningLayout/>}>
      <Route path="/" element={<Navigate to="/dashboard" replace />} />
      <Route element={<DictionaryLayout />}>
        <Route path="/dictionary" element={<DictionaryPage />} />
        <Route path="/dictionary/:id" element={<VocabularyDetailPage />} />
        <Route path="/kanji" element={<KanjiPage />} />
        <Route path="/kanji/:literal" element={<KanjiDetailPage />} />
      </Route>
      <Route path="/grammars" element={<GrammarListPage />} />
      <Route path="/grammars/:id" element={<GrammarDetailPage />} />
      <Route path="/dashboard" element={<DashboardPage/>}/><Route path="/notebook" element={<NotebookPage/>}/><Route path="/readings/mine" element={<MyReadingsPage/>}/><Route path="/readings" element={<ReadingListPage />} />
      <Route path="/readings/jlpt" element={<DokkaiLibraryPage/>}/><Route path="/readings/jlpt/attempts/:id" element={<DokkaiAttemptPage/>}/>
      <Route path="/readings/:id" element={<ReadingDetailPage />} />
      <Route path="/flashcards/review" element={<SrsReviewPage/>}/><Route path="/flashcards/:id/review" element={<SrsReviewPage/>}/><Route path="/flashcards" element={<FlashcardDecksPage />} />
      <Route path="/flashcards/:id" element={<FlashcardDeckPage />} />
      <Route path="/flashcards/:id/study" element={<FlashcardStudyPage />} />
      <Route path="/quiz" element={<QuizSetupPage/>}/><Route path="/quiz/:id" element={<QuizSessionPage/>}/>

      <Route path="*" element={<Navigate to="/dashboard" replace />} />
      </Route></Route>
    </Routes></Suspense></AuthProvider></MeaningLanguageProvider>
}

function LearningLayout(){const {user}=useAuth();return <FlashcardProvider key={user!.id}><NotebookProvider><AppShell><Outlet/></AppShell></NotebookProvider></FlashcardProvider>}

function PublicScriptsLayout(){return <AppShell><Outlet/></AppShell>}
