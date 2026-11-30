import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import KanjiStudy from '../src/components/KanjiStudy'
import KanjiVocabulary from '../src/components/KanjiVocabulary'
import KanjiPage from '../src/pages/KanjiPage'
import { kanjiStudyPage, kanjiStudyWords, type StudyPage } from '../src/api/kanjiStudyApi'
vi.mock('../src/api/kanjiStudyApi', () => ({ kanjiStudyPage: vi.fn(), kanjiStudyWords: vi.fn() }))
const item = (literal: string) => ({ literal, level: 5, order: 1, available: true, kanji: { literal, strokeCount: 4, grade: 1, jlptLevel: 5, frequency: 1, onReadings: ['ニチ'], kunReadings: ['ひ'], nanoriReadings: [], sinoVietnameseReadings: ['nhật'], englishMeanings: ['sun'], vietnameseMeanings: ['mặt trời'] } })
const page: StudyPage = { level: 5, total: 2, offset: 0, hasMore: true, levels: [{level:5,count:500},{level:4,count:650},{level:3,count:2000},{level:2,count:2500},{level:1,count:7000},{level:0,count:10}], items: [item('日')], sourceUrl: 'https://hanabira.org/kanji', sourceHash: 'hash' }
beforeEach(() => { vi.resetAllMocks(); vi.mocked(kanjiStudyPage).mockResolvedValue(page); vi.mocked(kanjiStudyWords).mockResolvedValue({ offset: 0, hasMore: false, items: [] }) })
afterEach(cleanup)
function mount() { render(<MemoryRouter initialEntries={['/scripts/kanji']}><KanjiStudy /></MemoryRouter>) }
it('shows database counts, loads more only on click and opens canonical details', async () => {
  mount(); const link = await screen.findByRole('link', { name: 'Học chữ 日' }); expect(link.getAttribute('href')).toBe('/kanji/%E6%97%A5')
  expect(screen.getByRole('button', { name: 'N1 7,000' })).toBeTruthy(); expect(kanjiStudyPage).toHaveBeenCalledTimes(1)
  vi.mocked(kanjiStudyPage).mockResolvedValueOnce({ ...page, offset: 1, hasMore: false, items: [item('月')] })
  fireEvent.click(screen.getByRole('button', { name: 'Xem thêm Kanji' })); await screen.findByRole('link', { name: 'Học chữ 月' })
  expect(screen.getByRole('link', { name: 'Học chữ 日' })).toBeTruthy()
  expect(vi.mocked(kanjiStudyPage).mock.calls[1][3]).toBe(1)
})
it('switches levels and reading display and keeps the current level search', async () => {
  mount(); await screen.findByRole('link', { name: 'Học chữ 日' })
  expect(screen.getByText('nhật')).toBeTruthy()
  expect(screen.queryByText('mặt trời')).toBeNull()
  fireEvent.click(screen.getByRole('button', { name: 'Hiện âm đọc' })); expect(screen.getByText('ニチ・ひ')).toBeTruthy()
  fireEvent.click(screen.getByRole('button', { name: 'N4 650' })); await waitFor(() => expect(vi.mocked(kanjiStudyPage).mock.lastCall?.[0]).toBe(4))
  fireEvent.change(screen.getByRole('searchbox'), { target: { value: 'nhật' } }); await waitFor(() => expect(vi.mocked(kanjiStudyPage).mock.lastCall?.[1]).toBe('nhật'))
})
it('retries a failed page and renders missing canonical data without a broken link', async () => {
  vi.mocked(kanjiStudyPage).mockRejectedValueOnce(new Error('Unavailable')); mount(); await screen.findByRole('alert')
  vi.mocked(kanjiStudyPage).mockResolvedValueOnce({ ...page, items: [{ ...item('日'), available: false, kanji: null }] })
  fireEvent.click(screen.getByRole('button', { name: 'Thử lại Kanji' })); await screen.findByText('Chưa có trong từ điển')
  expect(screen.queryByRole('link', { name: 'Học chữ 日' })).toBeNull()
})
it('loads vocabulary in groups of ten and shows both languages and matching written forms', async () => {
  const word = { id: 1, word: 'ひ', kanjiForms: ['日'], readings: ['ひ'], vietnameseMeanings: ['ngày'], englishMeanings: ['day'], jlptLevel: 5 }
  vi.mocked(kanjiStudyWords).mockResolvedValueOnce({ offset: 0, hasMore: true, items: [word] })
  render(<MemoryRouter><KanjiVocabulary literal="日" /></MemoryRouter>); await screen.findByText('ngày'); expect(screen.getByText('day')).toBeTruthy()
  expect(screen.getByRole('link', { name: /日/ }).getAttribute('href')).toBe('/dictionary/1')
  vi.mocked(kanjiStudyWords).mockResolvedValueOnce({ offset: 1, hasMore: false, items: [{ ...word, id: 2, word: '日本', kanjiForms: ['日本'] }] })
  fireEvent.click(screen.getByRole('button', { name: 'Xem thêm từ vựng' })); await screen.findByText('日本')
  expect(vi.mocked(kanjiStudyWords).mock.calls[1][1]).toBe(1)
})

it('opens the database grid on the Kanji dictionary entry page without a search', async () => {
  render(<MemoryRouter initialEntries={['/kanji']}><KanjiPage /></MemoryRouter>)
  expect(screen.getByRole('heading', {name:'Kanji theo JLPT'})).toBeTruthy()
  await screen.findByRole('link', {name:'Học chữ 日'})
  expect(vi.mocked(kanjiStudyPage).mock.lastCall?.slice(0,4)).toEqual([5,'','common',0])
})

it('shows unclassified database Kanji and uses the current database level counts', async () => {
  mount(); await screen.findByRole('link',{name:'Học chữ 日'})
  vi.mocked(kanjiStudyPage).mockResolvedValueOnce({...page,level:0,total:1,hasMore:false,items:[{...item('龘'),level:0,kanji:{...item('龘').kanji,jlptLevel:null}}]})
  fireEvent.click(screen.getByRole('button',{name:'Chưa phân cấp 10'}))
  await screen.findByRole('link',{name:'Học chữ 龘'})
  expect(screen.getByRole('heading',{name:'Chưa phân cấp 1 chữ'})).toBeTruthy()
  expect(vi.mocked(kanjiStudyPage).mock.lastCall?.[0]).toBe(0)
})
