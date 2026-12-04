import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { act, cleanup, fireEvent, render, screen } from '@testing-library/react'
import ReadingLookup from '../src/components/ReadingLookup'
import { searchVocabulary, type Vocabulary } from '../src/api/vocabularyApi'

vi.mock('../src/api/vocabularyApi', () => ({ searchVocabulary: vi.fn() }))
const japan: Vocabulary = { id: 1, word: '日本', readings: ['にほん'], kanjiForms: ['日本'], jlptLevel: null,
  senses: [{ order: 1, englishMeanings: ['Japan'], vietnameseMeanings: ['Nhật Bản'] }] }
const school: Vocabulary = { ...japan, id: 2, word: '学校', kanjiForms: ['学校'], readings: ['がっこう'],
  senses: [{ order: 1, englishMeanings: ['school'], vietnameseMeanings: ['trường học'] }] }
beforeEach(() => {
  Object.defineProperty(Range.prototype, 'getBoundingClientRect', { configurable: true, value: () => ({ left: 100, right: 180, top: 100, bottom: 130, width: 80, height: 30 }) })
  vi.mocked(searchVocabulary).mockResolvedValue([japan])
})
afterEach(() => { cleanup(); window.getSelection()?.removeAllRanges(); vi.resetAllMocks() })
function mount() {
  render(<ReadingLookup><article><p><ruby data-testid="japan">日本<rt>にほん</rt></ruby><span data-testid="school">学校</span></p></article></ReadingLookup>)
}
function select(id = 'japan') {
  const node = screen.getByTestId(id)
  fireEvent.pointerDown(node)
  const range = document.createRange()
  range.selectNodeContents(node)
  const selection = window.getSelection()!
  selection.removeAllRanges(); selection.addRange(range)
  fireEvent.pointerUp(node)
}
describe('Reading selection lookup', () => {
  it('waits for the small button and excludes ruby pronunciation from the query', async () => {
    mount(); select()
    expect(searchVocabulary).not.toHaveBeenCalled()
    expect(screen.queryByRole('dialog')).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Tra từ' }))
    await screen.findByText('Nhật Bản')
    expect(screen.getByText('Japan')).toBeTruthy()
    expect(searchVocabulary).toHaveBeenCalledWith('日本', expect.any(AbortSignal))
    expect(screen.getByRole('dialog', { name: 'Nghĩa của 日本' })).toBeTruthy()
    expect(screen.queryByRole('link')).toBeNull()
  })
  it('does not let a stale lookup replace a newly selected word', async () => {
    let finish!: (value: Vocabulary[]) => void
    vi.mocked(searchVocabulary).mockReturnValueOnce(new Promise(resolve => { finish = resolve })).mockResolvedValueOnce([school])
    mount(); select()
    fireEvent.click(screen.getByRole('button', { name: 'Tra từ' }))
    const oldSignal = vi.mocked(searchVocabulary).mock.calls[0][1]!
    select('school')
    expect(oldSignal.aborted).toBe(true)
    fireEvent.click(screen.getByRole('button', { name: 'Tra từ' }))
    await screen.findByText('trường học')
    await act(async () => { finish([japan]) })
    expect(screen.queryByText('Nhật Bản')).toBeNull()
    expect(screen.getByRole('dialog', { name: 'Nghĩa của 学校' })).toBeTruthy()
  })
  it('shows missing meanings without inventing a translation', async () => {
    vi.mocked(searchVocabulary).mockResolvedValue([{ ...japan, senses: [] }])
    mount(); select(); fireEvent.click(screen.getByRole('button', { name: 'Tra từ' }))
    await screen.findByText('Chưa có nghĩa tiếng Việt.')
    expect(screen.getByText('Chưa có nghĩa tiếng Anh.')).toBeTruthy()
  })
  it('handles not found and closes with Escape', async () => {
    vi.mocked(searchVocabulary).mockResolvedValue([])
    mount(); select(); fireEvent.click(screen.getByRole('button', { name: 'Tra từ' }))
    await screen.findByText('Chưa tìm thấy từ này trong từ điển.')
    fireEvent.keyDown(document, { key: 'Escape' })
    expect(screen.queryByRole('dialog')).toBeNull()
  })
  it('retries a failed request only on button click', async () => {
    vi.mocked(searchVocabulary).mockRejectedValueOnce(new Error('Unavailable'))
    mount(); select(); fireEvent.click(screen.getByRole('button', { name: 'Tra từ' }))
    await screen.findByRole('alert')
    expect(searchVocabulary).toHaveBeenCalledTimes(1)
    fireEvent.click(screen.getByRole('button', { name: 'Thử lại' }))
    await screen.findByText('Nhật Bản')
  })
  it('keeps the card open when scrolling inside it and closes on reading scroll', async () => {
    mount(); select(); fireEvent.click(screen.getByRole('button', { name: 'Tra từ' }))
    await screen.findByText('Nhật Bản')
    fireEvent.scroll(screen.getByRole('dialog'))
    expect(screen.getByRole('dialog')).toBeTruthy()
    fireEvent.scroll(window)
    expect(screen.queryByRole('dialog')).toBeNull()
  })
})

it('searches the selected base text even when selection begins inside furigana', async () => {
  mount()
  const ruby=screen.getByTestId('japan');const schoolNode=screen.getByTestId('school')
  const range=document.createRange();range.setStart(ruby.querySelector('rt')!.firstChild!,1);range.setEnd(schoolNode.firstChild!,2)
  window.getSelection()!.removeAllRanges();window.getSelection()!.addRange(range);fireEvent.pointerUp(schoolNode)
  fireEvent.click(screen.getByRole('button',{name:'Tra từ'}))
  await screen.findByRole('dialog',{name:'Nghĩa của 学校'})
  expect(searchVocabulary).toHaveBeenCalledWith('学校',expect.any(AbortSignal))
})
it('clears the previous prompt when a new selection contains only furigana', () => {
  mount();select()
  expect(screen.getByRole('button',{name:'Tra từ'})).toBeTruthy()
  const annotation=screen.getByTestId('japan').querySelector('rt')!
  const range=document.createRange();range.setStart(annotation.firstChild!,1);range.setEnd(annotation.firstChild!,3)
  window.getSelection()!.removeAllRanges();window.getSelection()!.addRange(range);fireEvent.pointerUp(annotation)
  expect(screen.queryByRole('button',{name:'Tra từ'})).toBeNull()
  expect(searchVocabulary).not.toHaveBeenCalled()
})
