import { act, cleanup, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import ExampleSentences from '../src/components/ExampleSentences'
import { setLanguage } from '../src/i18n/language'
import { prefetchExampleSentences } from '../src/api/exampleSentenceCache'
vi.mock('../src/api/exampleSentenceCache', () => ({ prefetchExampleSentences: vi.fn() }))
const sentence = { tatoebaId: 4702, japaneseText: '学校です。', vietnameseTranslations: ['Trường học.', 'Bản dịch thứ hai.'], englishTranslations: ['School.', 'Another translation.'], furigana: null }
beforeEach(() => { setLanguage('vi'); vi.mocked(prefetchExampleSentences).mockResolvedValue([sentence]) })
afterEach(() => {cleanup(); vi.clearAllMocks(); setLanguage('vi')})
it('shows one translation and switches language without refetching', async () => {
 render(<ExampleSentences keyword="学校" />)
 expect(await screen.findByText('Trường học.')).toBeTruthy()
 expect(screen.queryByText('Bản dịch thứ hai.')).toBeNull()
 act(() => setLanguage('en'))
 expect(screen.getByText('School.').getAttribute('lang')).toBe('en')
 expect(screen.queryByText('Trường học.')).toBeNull()
 expect(screen.queryByText('Another translation.')).toBeNull()
 expect(prefetchExampleSentences).toHaveBeenCalledTimes(1)
})
it('falls back to Vietnamese when English is missing', async () => {
 setLanguage('en'); vi.mocked(prefetchExampleSentences).mockResolvedValue([{...sentence, englishTranslations: [' ']}])
 render(<ExampleSentences keyword="学校" />)
 expect((await screen.findByText('Trường học.')).getAttribute('lang')).toBe('vi')
})
it('falls back to English when Vietnamese is missing', async () => {
 vi.mocked(prefetchExampleSentences).mockResolvedValue([{...sentence, vietnameseTranslations: [' ']}])
 render(<ExampleSentences keyword="学校" />)
 expect((await screen.findByText('School.')).getAttribute('lang')).toBe('en')
})
