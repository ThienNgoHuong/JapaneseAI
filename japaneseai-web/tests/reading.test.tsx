import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { ReadingDetailPage, ReadingListPage } from '../src/pages/ReadingPages'
import { readingDetail, readingSources, searchReadings } from '../src/api/readingApi'

vi.mock('../src/api/readingApi', async importOriginal => ({ ...await importOriginal<typeof import('../src/api/readingApi')>(), readingDetail: vi.fn(), readingSources: vi.fn(), searchReadings: vi.fn() }))
const point = { id: 1, title: '日本', author: 'Author', source: 'wikipedia', sourceName: 'Japanese Wikipedia', topic: '文化', summary: 'Summary', characterCount: 1000, coverMediaId: 4 }
beforeEach(() => {
  vi.mocked(readingSources).mockResolvedValue([{ key: 'wikipedia', name: 'Japanese Wikipedia', count: 10 }, { key: 'aozora', name: 'Aozora Bunko', count: 10 }])
  vi.mocked(searchReadings).mockResolvedValue({ items: [point], totalCount: 30, page: 1, pageSize: 20, totalPages: 2 })
  vi.mocked(readingDetail).mockResolvedValue({ ...point, sourceUrl: 'https://ja.wikipedia.org/wiki/test', revision: '1', license: 'CC BY-SA 4.0', licenseUrl: 'https://creativecommons.org/licenses/by-sa/4.0/', attribution: 'Wikipedia contributors', credits: 'Credits',
    sections: [{ id: 1, heading: '本文', blocks: [{ kind: 'paragraph', runs: [{ text: '日本', reading: 'にほん' }, { text: '<script>evil()</script>' }] }, { kind: 'image', mediaKey: 'image' }, { kind: 'image', mediaKey: 'skipped' }] }],
    media: [{ id: 4, key: 'image', altText: 'Mount Fuji', caption: 'Caption', width: 1200, height: 800, author: 'Photographer', license: 'CC BY 4.0', licenseUrl: 'https://creativecommons.org/licenses/by/4.0/', descriptionUrl: 'https://commons.wikimedia.org/wiki/File:test', status: 'Downloaded' },
      { id: 5, key: 'skipped', altText: 'Skipped image', caption: '', width: 0, height: 0, author: '', license: '', licenseUrl: '', descriptionUrl: '', status: 'Skipped' }] })
})
afterEach(() => { cleanup(); vi.resetAllMocks() })
function mount(url: string) {
  render(<MemoryRouter initialEntries={[url]}><Routes><Route path="/readings" element={<ReadingListPage />} /><Route path="/readings/:id" element={<ReadingDetailPage />} /></Routes></MemoryRouter>)
}
describe('Reading Practice', () => {
  it('filters source and length, resets page and keeps the search', async () => {
    mount('/readings?q=日本&page=2')
    await screen.findByRole('heading', { name: '日本' })
    fireEvent.click(screen.getByRole('link', { name: /Aozora Bunko/ }))
    await waitFor(() => expect(vi.mocked(searchReadings).mock.lastCall?.[0].get('source')).toBe('aozora'))
    expect(vi.mocked(searchReadings).mock.lastCall?.[0].get('page')).toBe('1')
    expect(vi.mocked(searchReadings).mock.lastCall?.[0].get('q')).toBe('日本')
    fireEvent.change(screen.getByRole('combobox'), { target: { value: 'short' } })
    await waitFor(() => expect(vi.mocked(searchReadings).mock.lastCall?.[0].get('length')).toBe('short'))
  })
  it('uses local thumbnails and gracefully handles missing images', async () => {
    mount('/readings')
    await screen.findByRole('heading', { name: '日本' })
    const img = document.querySelector('img')!
    expect(img.getAttribute('src')).toBe('/api/readings/media/4/thumbnail')
    fireEvent.error(img)
    expect(screen.getByText('Ảnh không khả dụng')).toBeTruthy()
  })
  it('renders safe ruby text and local images with attribution', async () => {
    mount('/readings/1?source=wikipedia&page=2')
    await screen.findByText('にほん')
    expect(document.querySelector('script')).toBeNull()
    expect(screen.getByText('<script>evil()</script>')).toBeTruthy()
    expect(screen.getByRole('img', { name: 'Mount Fuji' }).getAttribute('src')).toBe('/api/readings/media/4/original')
    expect(screen.queryByRole('img', { name: 'Skipped image' })).toBeNull()
    expect(screen.getByRole('link', { name: 'Photographer' }).getAttribute('href')).toContain('commons.wikimedia.org')
    fireEvent.click(screen.getByRole('button', { name: 'Ẩn furigana' }))
    expect(document.querySelector('.reading-content')?.classList.contains('hide-ruby')).toBe(true)
    fireEvent.click(screen.getByRole('button', { name: 'Tăng cỡ chữ' }))
    expect(document.querySelector('.reading-content')?.getAttribute('style')).toContain('22px')
    expect(screen.getByRole('link', { name: /Thư viện bài đọc/ }).getAttribute('href')).toBe('/readings?source=wikipedia&page=2')
  })
  it('defaults to one source and has no all-sources option', async () => {
    mount('/readings')
    await screen.findByRole('heading', { name: '日本' })
    expect(vi.mocked(searchReadings).mock.lastCall?.[0].get('source')).toBe('aozora')
    expect(screen.queryByRole('link', { name: /Tất cả/ })).toBeNull()
  })
  it('allows retry after a loading failure', async () => {
    vi.mocked(readingDetail).mockRejectedValueOnce(new Error('Unavailable'))
    mount('/readings/1')
    await screen.findByRole('alert')
    fireEvent.click(screen.getByRole('button', { name: 'Thử lại' }))
    await screen.findByText('にほん')
  })
})
