import { translate as t } from '../i18n/language'
import { getCachedJson } from './requestCache'

export interface GrammarLevel { level: number; count: number }
export interface GrammarSummary { id: number; title: string; jlptLevel: number; shortExplanation: string; formation: string; exampleCount: number }
export interface GrammarPage { items: GrammarSummary[]; totalCount: number; page: number; pageSize: number; totalPages: number }
export interface GrammarDetail extends GrammarSummary {
  longExplanation: string; language: string
  examples: { id: number; japanese: string; romaji: string; englishTranslation: string }[]
  sourceName: string; sourceUrl: string; license: string; licenseUrl: string
}
export function grammarLevels(signal: AbortSignal) {
  return getCachedJson<GrammarLevel[]>('/api/grammars/levels', t('Không tải được các cấp độ JLPT.'), signal)
}
export function searchGrammars(level: number, q: string, page: number, signal: AbortSignal) {
  const params = new URLSearchParams({ level: String(level), q, page: String(page), pageSize: '20' })
  return getCachedJson<GrammarPage>(`/api/grammars?${params}`, t('Không tải được danh sách ngữ pháp.'), signal)
}
export function grammarDetail(id: string, signal: AbortSignal) {
  return getCachedJson<GrammarDetail>(`/api/grammars/${id}`, t('Không tải được bài ngữ pháp.'), signal, t('Không tìm thấy bài ngữ pháp này.'))
}
