import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { GrammarListPage, GrammarDetailPage } from '../src/pages/GrammarPages'
import { grammarDetail, grammarLevels, searchGrammars } from '../src/api/grammarApi'

vi.mock('../src/api/grammarApi', () => ({ grammarDetail: vi.fn(), grammarLevels: vi.fn(), searchGrammars: vi.fn() }))
const point = { id: 17, title: '〜です', jlptLevel: 5, shortExplanation: 'Polite ending', formation: 'Noun + です', exampleCount: 1 }
beforeEach(() => {
  vi.mocked(grammarLevels).mockResolvedValue([{ level: 5, count: 136 }, { level: 4, count: 124 }])
  vi.mocked(searchGrammars).mockImplementation(async (_level, _q, page) => ({ items: [point], totalCount: 41, page, pageSize: 20, totalPages: 3 }))
  vi.mocked(grammarDetail).mockResolvedValue({ ...point, longExplanation: 'Explanation', language: 'eng', examples: [{ id: 1, japanese: '学生です。', romaji: 'Gakusei desu.', englishTranslation: 'I am a student.' }], sourceName: 'Hanabira', sourceUrl: 'https://hanabira.org', license: 'CC BY 4.0', licenseUrl: 'https://creativecommons.org/licenses/by/4.0/' })
})
afterEach(() => { cleanup(); vi.resetAllMocks() })
function mount(path: string) {
  render(<MemoryRouter initialEntries={[path]}><Routes>
    <Route path="/grammars" element={<GrammarListPage />} />
    <Route path="/grammars/:id" element={<GrammarDetailPage />} />
  </Routes></MemoryRouter>)
}
describe('Grammar navigation', () => {
  it('resets pagination when changing JLPT and preserves the query', async () => {
    mount('/grammars?level=5&page=2&q=polite')
    await screen.findByText('〜です')
    fireEvent.click(screen.getByRole('link', { name: /N4/ }))
    await waitFor(() => expect(searchGrammars).toHaveBeenLastCalledWith(4, 'polite', 1, expect.any(AbortSignal)))
  })
  it('paginates and resets page on search', async () => {
    mount('/grammars')
    await screen.findByText('〜です')
    fireEvent.click(screen.getByRole('button', { name: /Tiếp/ }))
    await waitFor(() => expect(searchGrammars).toHaveBeenLastCalledWith(5, '', 2, expect.any(AbortSignal)))
    fireEvent.change(screen.getByRole('searchbox'), { target: { value: 'polite' } })
    fireEvent.submit(screen.getByRole('search'))
    await waitFor(() => expect(searchGrammars).toHaveBeenLastCalledWith(5, 'polite', 1, expect.any(AbortSignal)))
  })
  it('opens detail, toggles romaji, credits the source, and returns to the same list', async () => {
    mount('/grammars?level=5&page=2&q=polite')
    await screen.findByText('〜です')
    fireEvent.click(screen.getByRole('link', { name: /〜です/ }))
    await screen.findByText('学生です。')
    expect(screen.queryByText('Gakusei desu.')).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Hiện romaji' }))
    expect(screen.getByText('Gakusei desu.')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'CC BY 4.0' }).getAttribute('href')).toContain('creativecommons.org')
    fireEvent.click(screen.getByRole('link', { name: /Danh sách ngữ pháp/ }))
    await screen.findByText('〜です')
    expect(searchGrammars).toHaveBeenLastCalledWith(5, 'polite', 2, expect.any(AbortSignal))
  })
  it('shows a retryable error', async () => {
    vi.mocked(grammarDetail).mockRejectedValueOnce(new Error('Unavailable'))
    mount('/grammars/17')
    await screen.findByRole('alert')
    fireEvent.click(screen.getByRole('button', { name: 'Thử lại' }))
    await screen.findByText('学生です。')
    expect(grammarDetail).toHaveBeenCalledTimes(2)
  })
  it('rejects malformed detail IDs without a request', async () => {
    mount('/grammars/invalid')
    await screen.findByRole('alert')
    expect(grammarDetail).not.toHaveBeenCalled()
  })
})
