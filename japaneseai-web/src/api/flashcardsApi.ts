import { translate as t } from '../i18n/language'
import { secureFetch } from './authApi'
import { createRequestCache } from './requestCache'

export type FlashcardSource = 'manual' | 'vocabulary' | 'kanji' | 'grammar' | 'reading'
export interface FlashcardDraft { front: string; back: string; reading?: string; example?: string; notes?: string; sourceKind?: FlashcardSource; sourceId?: string | null; sourceLabel?: string }
export interface Deck { id: string; name: string; description: string; cardCount: number; updatedAt: string; version: string }
export interface Flashcard extends FlashcardDraft { id: string; deckId: string; version: string; sourceKind: FlashcardSource }
export interface CardPage { deck: Deck; items: Flashcard[]; total: number; offset: number; hasMore: boolean }

const deckListCache = createRequestCache<Deck[]>({ ttl: 15_000, maxEntries: 4 })
const cardPageDedup = createRequestCache<CardPage>({ ttl: 0, maxEntries: 16 })

export function clearFlashcardCache() {
  deckListCache.clear()
  cardPageDedup.clear()
}

async function raw<T>(url: string, method = 'GET', body?: unknown, signal?: AbortSignal): Promise<T> {
  const response = await secureFetch(`/api/flashcards/${url}`, {
    method,
    signal,
    credentials: 'same-origin',
    headers: { 'X-Flashcards-Request': '1', ...(body === undefined ? {} : { 'Content-Type': 'application/json' }) },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  if (!response.ok) {
    const data = await response.json().catch(() => null)
    throw new Error(data?.message ?? (response.status === 404 ? t('Không tìm thấy bộ thẻ hoặc thẻ này.') : t('Không lưu hoặc tải được flashcard. Hãy thử lại.')))
  }
  return response.status === 204 ? undefined as T : response.json() as Promise<T>
}

export const listDecks = (signal?: AbortSignal) =>
  deckListCache('decks', requestSignal => raw<Deck[]>('decks', 'GET', undefined, requestSignal), signal)

export const saveDeck = async (input: { name: string; description: string; version?: string }, id?: string) => {
  const saved = await raw<Deck>(id ? `decks/${id}` : 'decks', id ? 'PUT' : 'POST', input)
  deckListCache.clear()
  return saved
}

export const deleteDeck = async (deck: Deck) => {
  await raw<void>(`decks/${deck.id}?version=${encodeURIComponent(deck.version)}`, 'DELETE')
  clearFlashcardCache()
}

export const deckCards = (id: string, offset = 0, q = '', signal?: AbortSignal) => {
  const url = `decks/${id}/cards?${new URLSearchParams({ offset: String(offset), limit: '40', q })}`
  return cardPageDedup(url, requestSignal => raw<CardPage>(url, 'GET', undefined, requestSignal), signal)
}

export const saveCard = async (input: FlashcardDraft & { deckId: string; version?: string }, id?: string) => {
  const saved = await raw<Flashcard>(id ? `cards/${id}` : 'cards', id ? 'PUT' : 'POST', input)
  deckListCache.clear()
  return saved
}

export const deleteCard = async (card: Flashcard) => {
  await raw<void>(`cards/${card.id}?version=${encodeURIComponent(card.version)}`, 'DELETE')
  deckListCache.clear()
}

export const sourceLink = (draft: FlashcardDraft) => {
  if (!draft.sourceId || draft.sourceKind === 'manual') return undefined
  const prefix = { vocabulary: '/dictionary/', kanji: '/kanji/', grammar: '/grammars/', reading: '/readings/' }
  return draft.sourceKind && draft.sourceKind in prefix ? `${prefix[draft.sourceKind as keyof typeof prefix]}${encodeURIComponent(draft.sourceId)}` : undefined
}

export function vocabularyDraft(item: { id: number; word: string; readings: string[]; senses: { vietnameseMeanings: string[]; englishMeanings: string[] }[] }, source?: FlashcardDraft): FlashcardDraft {
  const vi = [...new Set(item.senses.flatMap(x => x.vietnameseMeanings))].join('; ')
  const en = [...new Set(item.senses.flatMap(x => x.englishMeanings))].join('; ')
  return { front: item.word, back: [vi, en].filter(Boolean).join('\n'), reading: item.readings.join('・'), sourceKind: 'vocabulary', sourceId: String(item.id), sourceLabel: item.word, ...source }
}
