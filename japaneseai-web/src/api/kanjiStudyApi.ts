import { translate as t } from '../i18n/language'
import { getCachedJson } from './requestCache'
import type { Kanji } from './kanjiApi'
export interface StudyItem { literal: string; level: number; order: number; available: boolean; kanji: Kanji | null }
export interface StudyPage { level: number; total: number; offset: number; hasMore: boolean; levels: { level: number; count: number }[]; items: StudyItem[]; sourceUrl: string; sourceHash: string }
export interface StudyWord { id: number; word: string; kanjiForms: string[]; readings: string[]; englishMeanings: string[]; vietnameseMeanings: string[]; jlptLevel: number | null }
export interface StudyWords { items: StudyWord[]; offset: number; hasMore: boolean }
export function kanjiStudyPage(level: number, q: string, sort: string, offset: number, signal: AbortSignal) {
  const params = new URLSearchParams({ level: String(level), q, sort, offset: String(offset), limit: '80' })
  return getCachedJson<StudyPage>(`/api/kanji-study?${params}`, t('Không tải được danh sách Kanji.'), signal)
}
export function kanjiStudyWords(literal: string, offset: number, signal: AbortSignal) {
  return getCachedJson<StudyWords>(`/api/kanji-study/${encodeURIComponent(literal)}/vocabulary?offset=${offset}&limit=10`, t('Không tải được từ vựng liên quan.'), signal)
}
