import { MeaningLanguageSelect } from '../src/components/MeaningLanguage'
import { render, screen, fireEvent, cleanup } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, expect, it, vi } from 'vitest'
import RelatedSearchCard from '../src/components/RelatedSearchCard'

afterEach(() => { cleanup(); vi.unstubAllGlobals() })

it('uses selected vocabulary readings and keeps the original query while loading more', async () => {
  const fetchMock = vi.fn(async (input: RequestInfo | URL) => {
    const url = new URL(String(input), 'http://localhost')
    const offset = Number(url.searchParams.get('offset') ?? 0)
    const values = Array.from({ length: 13 }, (_, index) => ({
      id: index + 80000, word: index === 0 ? '\u5e95\u9769' : 'word-' + index,
      readings: ['\u305d\u3053\u304c\u308f'], senses: [],
    }))
    return new Response(JSON.stringify(values.slice(offset, offset + 11)))
  })
  vi.stubGlobal('fetch', fetchMock)
  const view = render(<MemoryRouter><RelatedSearchCard mode="vocabulary" query={"\u305d\u3053\u305d\u3053"} vocabularyId={577} sourceLabel={"\u305d\u3053\u305d\u3053"} /></MemoryRouter>)
  await screen.findByRole('link', { name: /\u5e95\u9769/ })
  expect(String(fetchMock.mock.calls[0][0])).toBe('/api/vocabularies/577/related?limit=11&offset=0')
  expect(screen.getAllByRole('link')).toHaveLength(10)
  expect(screen.getAllByRole('link')[0].getAttribute('href')).toContain('q=%E3%81%9D%E3%81%93%E3%81%9D%E3%81%93')
  fireEvent.click(screen.getByRole('button', { name: '\u0058\u0065\u006d \u0074\u0068\u00ea\u006d' }))
  await screen.findByRole('link', { name: /word-12/ })
  expect(screen.getAllByRole('link')).toHaveLength(13)
  expect(String(fetchMock.mock.calls[1][0])).toContain('offset=10')
  view.rerender(<MemoryRouter><RelatedSearchCard mode="vocabulary" query={"\u305d\u3053\u305d\u3053"} vocabularyId={82142} sourceLabel={"\u5e95\u9769"} /></MemoryRouter>)
  await vi.waitFor(() => expect(String(fetchMock.mock.calls[2][0])).toBe('/api/vocabularies/82142/related?limit=11&offset=0'))
  await vi.waitFor(() => expect(screen.getAllByRole('link')).toHaveLength(10))
})

it('switches related meanings without refetching and falls back for untranslated senses', async () => {
  const fetchMock=vi.fn(async()=>new Response(JSON.stringify([{id:987654,word:'語',readings:['ご'],senses:[{order:1,vietnameseMeanings:['bản Việt'],englishMeanings:['English selected']},{order:2,vietnameseMeanings:['nghĩa duy nhất'],englishMeanings:[]}]}])))
  vi.stubGlobal('fetch',fetchMock)
  render(<MemoryRouter><MeaningLanguageSelect/><RelatedSearchCard mode="vocabulary" query="locale-fallback-test"/></MemoryRouter>)
  await screen.findByText('bản Việt; nghĩa duy nhất')
  fireEvent.click(screen.getByRole('button',{name:'Ngôn ngữ'}));fireEvent.click(screen.getByRole('option',{name:'English'}))
  expect(screen.getByText('English selected; nghĩa duy nhất')).toBeTruthy()
  expect(screen.queryByText('bản Việt; nghĩa duy nhất')).toBeNull()
  expect(fetchMock).toHaveBeenCalledTimes(1)
})
