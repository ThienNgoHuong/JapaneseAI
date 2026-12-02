export type FlashcardSource = 'manual' | 'vocabulary' | 'kanji' | 'grammar' | 'reading'
export interface FlashcardDraft { front: string; back: string; reading?: string; example?: string; notes?: string; sourceKind?: FlashcardSource; sourceId?: string | null; sourceLabel?: string }
export interface Deck { id: string; name: string; description: string; cardCount: number; updatedAt: string; version: string }
export interface Flashcard extends FlashcardDraft { id: string; deckId: string; version: string; sourceKind: FlashcardSource }
export interface CardPage { deck: Deck; items: Flashcard[]; total: number; offset: number; hasMore: boolean }
let profile: Promise<void> | undefined
async function raw<T>(url: string, method = 'GET', body?: unknown, signal?: AbortSignal): Promise<T> {
  const response = await fetch(`/api/flashcards/${url}`, { method, signal, credentials: 'same-origin', headers: { 'X-Flashcards-Request': '1', ...(body === undefined ? {} : { 'Content-Type': 'application/json' }) }, body: body === undefined ? undefined : JSON.stringify(body) })
  if (!response.ok) {
    const data = await response.json().catch(() => null)
    throw new Error(data?.message ?? (response.status === 404 ? 'Flashcards chưa khả dụng. Hãy chạy API ở Development và kiểm tra cấu hình.' : 'Không lưu hoặc tải được flashcard. Hãy thử lại.'))
  }
  return response.status === 204 ? undefined as T : response.json() as Promise<T>
}
async function request<T>(url: string, method = 'GET', body?: unknown, signal?: AbortSignal) {
  profile ??= raw<void>('profile', 'POST').catch(error => { profile = undefined; throw error })
  await profile
  return raw<T>(url, method, body, signal)
}
export const listDecks = (signal?: AbortSignal) => request<Deck[]>('decks', 'GET', undefined, signal)
export const saveDeck = (input: {name: string; description: string; version?: string}, id?: string) => request<Deck>(id ? `decks/${id}` : 'decks', id ? 'PUT' : 'POST', input)
export const deleteDeck = (deck: Deck) => request<void>(`decks/${deck.id}?version=${encodeURIComponent(deck.version)}`, 'DELETE')
export const deckCards = (id: string, offset = 0, q = '', signal?: AbortSignal) => request<CardPage>(`decks/${id}/cards?${new URLSearchParams({offset:String(offset),limit:'40',q})}`, 'GET', undefined, signal)
export const saveCard = (input: FlashcardDraft & {deckId: string; version?: string}, id?: string) => request<Flashcard>(id ? `cards/${id}` : 'cards', id ? 'PUT' : 'POST', input)
export const deleteCard = (card: Flashcard) => request<void>(`cards/${card.id}?version=${encodeURIComponent(card.version)}`, 'DELETE')
export const sourceLink = (draft: FlashcardDraft) => {
  if (!draft.sourceId || draft.sourceKind === 'manual') return undefined
  const prefix = {vocabulary:'/dictionary/',kanji:'/kanji/',grammar:'/grammars/',reading:'/readings/'}
  return draft.sourceKind && draft.sourceKind in prefix ? `${prefix[draft.sourceKind as keyof typeof prefix]}${encodeURIComponent(draft.sourceId)}` : undefined
}
export function vocabularyDraft(item: {id: number; word: string; readings: string[]; senses: {vietnameseMeanings: string[]; englishMeanings: string[]}[]}, source?: FlashcardDraft): FlashcardDraft {
  const vi = [...new Set(item.senses.flatMap(x => x.vietnameseMeanings))].join('; ')
  const en = [...new Set(item.senses.flatMap(x => x.englishMeanings))].join('; ')
  return {front:item.word,back:[vi,en].filter(Boolean).join('\n'),reading:item.readings.join('・'),sourceKind:'vocabulary',sourceId:String(item.id),sourceLabel:item.word,...source}
}
