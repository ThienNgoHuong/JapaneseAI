import { resolveApiUrl } from './apiConfig'
import { translate as t } from '../i18n/language'
import { getCachedJson } from './requestCache'

export interface ReadingSource { key: string; name: string; count: number }
export interface ReadingSummary { id: number; title: string; author: string; source: string; sourceName: string; topic: string; summary: string; characterCount: number; coverMediaId: number | null; coverAuthor?: string; coverLicense?: string }
export interface ReadingPage { items: ReadingSummary[]; totalCount: number; page: number; pageSize: number; totalPages: number }
export interface ReadingRun { text: string; reading?: string; readingOrigin?: 'source' | 'local' }
export type ReadingBlock =
  | { kind: 'paragraph'; runs: ReadingRun[] }
  | { kind: 'list'; ordered: boolean; items: ReadingRun[][] }
  | { kind: 'table'; rows: ReadingRun[][][] }
  | { kind: 'image'; mediaKey: string }
export interface ReadingMedia { id: number; key: string; altText: string; caption: string; width: number; height: number; author: string; license: string; licenseUrl: string; descriptionUrl: string; status: string }
export interface ReadingDetail {
  id: number; title: string; author: string; source: string; sourceName: string; topic: string; characterCount: number
  sourceUrl: string; revision: string; license: string; licenseUrl: string; attribution: string; credits: string
  sections: { id: number; heading: string; blocks: ReadingBlock[] }[]; media: ReadingMedia[]
}
export const readingImageUrl = (id: number, thumbnail = false) => resolveApiUrl(`/api/readings/media/${id}/${thumbnail ? 'thumbnail' : 'original'}`)
export const readingSources = (signal: AbortSignal) => getCachedJson<ReadingSource[]>('/api/readings/sources', t('Không tải được các nguồn đọc.'), signal)
export const searchReadings = (params: URLSearchParams, signal: AbortSignal) => getCachedJson<ReadingPage>(`/api/readings?${params}`, t('Không tải được danh sách bài đọc.'), signal)
export const readingDetail = (id: string, signal: AbortSignal) => getCachedJson<ReadingDetail>(`/api/readings/${id}`, t('Không tải được bài đọc.'), signal, t('Không tìm thấy bài đọc này.'))

export const DEFAULT_READING_SOURCE = 'aozora'
export const READING_SOURCE_OPTIONS = [
  { key: 'aozora', name: 'Aozora Bunko' },
  { key: 'digital-agency', name: 'Digital Agency' },
  { key: 'wikipedia', name: 'Japanese Wikipedia' },
] as const
