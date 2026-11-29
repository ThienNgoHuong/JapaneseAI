import { render, screen, fireEvent, cleanup } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, expect, it, vi } from 'vitest'
import RelatedSearchCard from '../src/components/RelatedSearchCard'

afterEach(() => { cleanup(); vi.unstubAllGlobals() })

it.each(['vocabulary', 'kanji'] as const)('loads ten %s entries and requests the next page only on click', async mode => {
  const fetchMock = vi.fn(async (input: RequestInfo | URL) => {
    const url = new URL(String(input), 'http://localhost')
    const offset = Number(url.searchParams.get('offset') ?? 0)
    const limit = Number(url.searchParams.get('limit'))
    const data = Array.from({ length: 23 }, (_, index) => mode === 'kanji'
      ? { literal: String(index), sinoVietnameseReadings: [], vietnameseMeanings: [], englishMeanings: [] }
      : { id: index, word: String(index), readings: [], senses: [] })
    return new Response(JSON.stringify(data.slice(offset, offset + limit)))
  })
  vi.stubGlobal('fetch', fetchMock)
  render(<MemoryRouter><RelatedSearchCard mode={mode} query={'pagination-' + mode} /></MemoryRouter>)
  await screen.findByRole('button', { name: 'Xem thêm' })
  expect(screen.getAllByRole('link')).toHaveLength(10)
  expect(fetchMock).toHaveBeenCalledTimes(1)
  fireEvent.click(screen.getByRole('button', { name: 'Xem thêm' }))
  await screen.findByRole('link', { name: '19' })
  expect(screen.getAllByRole('link')).toHaveLength(20)
  expect(String(fetchMock.mock.calls[1][0])).toContain('offset=10')
  fireEvent.click(screen.getByRole('button', { name: 'Xem thêm' }))
  await screen.findByRole('link', { name: '22' })
  expect(screen.getAllByRole('link')).toHaveLength(23)
  expect(screen.queryByRole('button', { name: 'Xem thêm' })).toBeNull()
})
