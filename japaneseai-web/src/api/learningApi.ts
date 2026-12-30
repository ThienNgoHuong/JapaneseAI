import { secureFetch } from './authApi'
import { translate as t } from '../i18n/language'

function extractErrorMessage(data: unknown, status: number): string {
  if (data && typeof data === 'object') {
    const record = data as { message?: unknown; title?: unknown; errors?: Record<string, string[]> }
    if (typeof record.message === 'string' && record.message.trim()) return record.message
    if (record.errors && typeof record.errors === 'object') {
      const first = Object.values(record.errors).flat().find(v => typeof v === 'string' && v.trim())
      if (first) return first
    }
  }
  if (status === 403) return 'Bạn không có quyền thực hiện thao tác này.'
  if (status === 404) return 'Không tìm thấy dữ liệu yêu cầu.'
  if (status === 429) return 'Bạn thao tác quá nhanh. Hãy chờ một lát rồi thử lại.'
  if (status >= 500) return 'Hệ thống đang gặp sự cố. Hãy thử lại sau ít phút.'
  return 'Không tải hoặc lưu được dữ liệu. Hãy thử lại.'
}

export async function learningRequest<T>(path: string, method = 'GET', body?: unknown, signal?: AbortSignal, keepalive = false): Promise<T> {
  const response = await secureFetch('/api/' + path, {
    method,
    signal,
    keepalive,
    credentials: 'same-origin',
    headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  if (!response.ok) {
    const data = await response.json().catch(() => null)
    throw new Error(t(extractErrorMessage(data, response.status)))
  }
  if (response.status === 204) return undefined as T
  return response.json() as Promise<T>
}

export interface NotebookEntry { id: string; kind: 'manual' | 'vocabulary' | 'kanji'; sourceId?: string; word: string; reading: string; vietnamese: string; english: string; notes: string; context: string; sourceLabel: string; status: 'Learning' | 'Known'; version: string }
export type NotebookDraft = Partial<NotebookEntry> & { word: string }
export interface PersonalReading { articleId: number; title?: string; bookmarked?: boolean; status?: string; sectionId?: number; blockIndex?: number; offset?: number; progress?: number; maxProgress?: number; revision?: string; version?: string }
export interface LearningSettings { dailyGoal: number; newCardsPerDay: number; timeZone: string; version: string }
export interface Activity { id: string; kind: string; entityId: string; title: string; occurredAt: string; localDate: string }
export interface Dashboard { settings: LearningSettings; due: number; newAvailable: number; reviewed: number; streak: number; known: number; activity: { date: string; count: number }[]; history: Activity[]; continueReading: PersonalReading[] }
export interface ReviewCard { card: string; front: string; back: string; reading: string; example: string; cardVersion: string; stateVersion?: string; stage: string; intervals: { grade: string; seconds: number }[] }
export interface ReviewQueue { total: number; due: number; newAvailable: number; items: ReviewCard[] }
export interface ReviewState { cardId: string; front: string; state?: { stage: string; dueAt: string; paused: boolean; version: string } }
export interface Quiz { id: string; subject: string; mode: string; level: number; status: string; version: string; total: number; score: number; questions: { prompt: string; kind: 'vocabulary' | 'kanji'; sourceId: string; options: string[]; answer: number | null; correct: number | null }[] }
