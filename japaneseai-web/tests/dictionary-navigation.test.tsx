import { StrictMode } from 'react'
import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../src/App'
import { searchVocabulary, getVocabularyById, type Vocabulary } from '../src/api/vocabularyApi'
import { searchKanji, getKanjiByLiteral, type Kanji } from '../src/api/kanjiApi'
import { searchExampleSentences } from '../src/api/exampleSentenceApi'

vi.mock('../src/api/vocabularyApi', () => ({
    searchVocabulary: vi.fn(), getVocabularyById: vi.fn(),
}))
vi.mock('../src/api/kanjiApi', () => ({
    searchKanji: vi.fn(), getKanjiByLiteral: vi.fn(),
}))
vi.mock('../src/api/exampleSentenceApi', () => ({ searchExampleSentences: vi.fn() }))
vi.mock('../src/components/KanjiStrokeOrder', () => ({
    default: ({ literal }: { literal: string }) => <div>Thứ tự nét {literal}</div>,
}))

const vocabulary: Vocabulary[] = ['漢字', '学校', '水'].map((word, index) => ({
    id: index + 1, word, kanjiForms: [word], readings: [word], jlptLevel: 5,
    senses: [{ order: 1, vietnameseMeanings: ['Nghĩa tiếng Việt'], englishMeanings: [] }],
}))

function kanji(literal: string): Kanji {
    return {
        literal, strokeCount: 8, grade: 1, jlptLevel: 5, frequency: 1,
        onReadings: ['ガク'], kunReadings: ['まなぶ'], nanoriReadings: [],
        englishMeanings: ['study'], vietnameseMeanings: ['học'],
        sinoVietnameseReadings: [literal === '学' ? 'HỌC' : literal === '校' ? 'HIỆU' : literal],
    }
}

function deferred<T>() {
    let resolve!: (value: T) => void
    const promise = new Promise<T>(done => { resolve = done })
    return { promise, resolve }
}

function mount(url = '/dictionary/1?q=漢字', strict = false) {
    const router = createMemoryRouter([{ path: '*', element: <App /> }], { initialEntries: [url] })
    const view = <RouterProvider router={router} />
    render(strict ? <StrictMode>{view}</StrictMode> : view)
    return router
}

function input() { return screen.getByRole('combobox', { name: 'Nhập từ cần tra cứu' }) as HTMLInputElement }
function edit(value: string) { fireEvent.input(input(), { target: { value } }) }
function switchTab(mode: 'kanji' | 'vocabulary') {
    fireEvent.click(screen.getByRole('link', { name: mode === 'kanji' ? /漢 Kanji/ : /あ Từ vựng/ }))
}
function query(router: ReturnType<typeof mount>) {
    return new URLSearchParams(router.state.location.search).get('q')
}
async function expectDetail(router: ReturnType<typeof mount>, path: string, keyword: string) {
    await waitFor(() => {
        expect(decodeURIComponent(router.state.location.pathname)).toBe(path)
        expect(query(router)).toBe(keyword)
        expect(input().value).toBe(keyword)
    })
}

beforeEach(() => {
    vi.clearAllMocks()
    vi.mocked(searchVocabulary).mockImplementation(async q => vocabulary.filter(item => item.word === q))
    vi.mocked(getVocabularyById).mockImplementation(async id => vocabulary.find(item => item.id === id)!)
    vi.mocked(searchKanji).mockImplementation(async q => Array.from(q).map(kanji))
    vi.mocked(getKanjiByLiteral).mockImplementation(async literal => kanji(literal))
    vi.mocked(searchExampleSentences).mockResolvedValue([])
})

afterEach(() => {
    cleanup()
    vi.useRealTimers()
})

describe('Dictionary navigation', () => {
    it('switches using the edited keyword before the suggestion debounce finishes', async () => {
        const router = mount()
        await screen.findByRole('heading', { name: '漢字' })
        const originalInput = input()
        edit('学校')
        switchTab('kanji')
        await expectDetail(router, '/kanji/学', '学校')
        await screen.findByRole('heading', { name: 'HỌC' })
        expect(input()).toBe(originalInput)
        expect(vi.mocked(searchKanji).mock.calls.every(([q]) => q === '学校')).toBe(true)
    })

    it.each(['', '   '])('opens the default tab for a cleared/blank keyword (%j)', async value => {
        const router = mount()
        await screen.findByRole('heading', { name: '漢字' })
        edit(value)
        switchTab('kanji')
        await waitFor(() => {
            expect(router.state.location.pathname).toBe('/kanji')
            expect(router.state.location.search).toBe('')
            expect(input().value).toBe('')
        })
        expect(screen.queryByRole('heading', { name: '漢字' })).toBeNull()
        expect(searchKanji).not.toHaveBeenCalled()
        switchTab('vocabulary')
        await waitFor(() => expect(router.state.location.pathname).toBe('/dictionary'))
        expect(input().value).toBe('')
        expect(query(router)).toBeNull()
    })

    it('uses the clear button without restoring the old keyword on tab switch', async () => {
        const router = mount()
        await screen.findByRole('heading', { name: '漢字' })
        fireEvent.click(screen.getByRole('button', { name: 'Xóa từ tìm kiếm' }))
        switchTab('kanji')
        await waitFor(() => expect(router.state.location.pathname).toBe('/kanji'))
        expect(input().value).toBe('')
        expect(query(router)).toBeNull()
        expect(searchKanji).not.toHaveBeenCalled()
    })

    it('restores URL, input and details through Back/Forward without losing either cache', async () => {
        const router = mount()
        await screen.findByRole('heading', { name: '漢字' })
        edit('学校')
        switchTab('kanji')
        await expectDetail(router, '/kanji/学', '学校')
        await screen.findByRole('heading', { name: 'HỌC' })
        switchTab('vocabulary')
        await expectDetail(router, '/dictionary/2', '学校')
        await screen.findByRole('heading', { name: '学校' })
        const vocabularyCalls = vi.mocked(searchVocabulary).mock.calls.length
        const kanjiCalls = vi.mocked(searchKanji).mock.calls.length

        await act(async () => { await router.navigate(-1) })
        await expectDetail(router, '/kanji/学', '学校')
        await screen.findByRole('heading', { name: 'HỌC' })
        await act(async () => { await router.navigate(1) })
        await expectDetail(router, '/dictionary/2', '学校')
        await screen.findByRole('heading', { name: '学校' })
        expect(searchVocabulary).toHaveBeenCalledTimes(vocabularyCalls)
        expect(searchKanji).toHaveBeenCalledTimes(kanjiCalls)
        await act(async () => { await router.navigate('/dictionary') })
        await waitFor(() => expect(input().value).toBe(''))
    })

    it('opens an empty-state example through the shared layout with q in the detail URL', async () => {
        const router = mount('/dictionary')
        fireEvent.click(screen.getByRole('button', { name: '学校' }))
        await expectDetail(router, '/dictionary/2', '学校')
        await screen.findByRole('heading', { name: '学校' })
        expect(searchVocabulary).toHaveBeenCalledTimes(1)
    })

    it('keeps keyboard suggestions and cached search working', async () => {
        const router = mount('/dictionary')
        edit('学校')
        await screen.findByRole('option', { name: /学校/ })
        fireEvent.keyDown(input(), { key: 'ArrowDown' })
        expect(input().getAttribute('aria-activedescendant')).toBe('dictionary-suggestion-0')
        fireEvent.keyDown(input(), { key: 'Enter' })
        await expectDetail(router, '/dictionary/2', '学校')
        await screen.findByRole('heading', { name: '学校' })
        expect(screen.queryByRole('listbox')).toBeNull()
        expect(searchVocabulary).toHaveBeenCalledTimes(1)
    })

    it('keeps mouse selection and Escape working', async () => {
        const router = mount('/dictionary')
        edit('学校')
        await screen.findByRole('option', { name: /学校/ })
        fireEvent.keyDown(input(), { key: 'Escape' })
        expect(screen.queryByRole('listbox')).toBeNull()
        fireEvent.focus(input())
        fireEvent.click(screen.getByRole('option', { name: /学校/ }))
        await expectDetail(router, '/dictionary/2', '学校')
    })

    it('does not search or submit during Japanese composition; searches the committed text', async () => {
        const router = mount('/dictionary')
        vi.useFakeTimers()
        fireEvent.compositionStart(input())
        edit('がっこう')
        expect(fireEvent.keyDown(input(), { key: 'Enter', isComposing: true, keyCode: 229 })).toBe(false)
        fireEvent.submit(input().closest('form')!)
        await act(async () => { await vi.advanceTimersByTimeAsync(700) })
        expect(searchVocabulary).not.toHaveBeenCalled()
        expect(router.state.location.pathname).toBe('/dictionary')

        fireEvent.input(input(), { target: { value: '学校' } })
        fireEvent.compositionEnd(input(), { data: '学校' })
        await act(async () => { await vi.advanceTimersByTimeAsync(600) })
        vi.useRealTimers()
        await screen.findByRole('option', { name: /学校/ })
        expect(searchVocabulary).toHaveBeenCalledTimes(1)
        expect(vi.mocked(searchVocabulary).mock.calls[0][0]).toBe('学校')
        fireEvent.submit(input().closest('form')!)
        await expectDetail(router, '/dictionary/2', '学校')
        expect(searchVocabulary).toHaveBeenCalledTimes(1)
    })

    it('takes the latest input even when a tab is clicked during composition', async () => {
        const router = mount()
        await screen.findByRole('heading', { name: '漢字' })
        fireEvent.compositionStart(input())
        edit('学校')
        switchTab('kanji')
        await expectDetail(router, '/kanji/学', '学校')
        await screen.findByRole('heading', { name: 'HỌC' })
        edit('水')
        await screen.findByRole('option', { name: /水/ })
        expect(vi.mocked(searchKanji).mock.calls.some(([q]) => q === '水')).toBe(true)
    })

    it('does not let a late previous search navigate over a cleared tab', async () => {
        const pending = deferred<Kanji[]>()
        vi.mocked(searchKanji).mockReturnValueOnce(pending.promise)
        const router = mount('/kanji?q=漢字')
        await waitFor(() => expect(searchKanji).toHaveBeenCalledTimes(1))
        edit('')
        switchTab('vocabulary')
        await waitFor(() => expect(router.state.location.pathname).toBe('/dictionary'))
        await act(async () => { pending.resolve([kanji('漢')]) })
        expect(router.state.location.pathname).toBe('/dictionary')
        expect(query(router)).toBeNull()
        expect(input().value).toBe('')
    })

    it('keeps sidebar/header/search mounted while only a sibling Kanji detail loads', async () => {
        const router = mount('/kanji/学?q=学校')
        await screen.findByRole('heading', { name: 'HỌC' })
        const relatedLink = await screen.findByRole('link', { name: '校' })
        const sidebar = document.querySelector('.related-kanji')
        const header = document.querySelector('.site-header')
        const searchInput = input()
        const searchCalls = vi.mocked(searchKanji).mock.calls.length
        const detailCalls = vi.mocked(getKanjiByLiteral).mock.calls.length
        const pending = deferred<Kanji>()
        vi.mocked(getKanjiByLiteral).mockImplementation(async literal =>
            literal === '校' ? pending.promise : kanji(literal),
        )

        fireEvent.click(relatedLink)
        await expectDetail(router, '/kanji/校', '学校')
        await screen.findByText('Đang tải Kanji...')
        expect(document.querySelector('.related-kanji')).toBe(sidebar)
        expect(screen.getByRole('link', { name: '校' })).toBe(relatedLink)
        expect(document.querySelector('.site-header')).toBe(header)
        expect(input()).toBe(searchInput)
        expect(getKanjiByLiteral).toHaveBeenCalledTimes(detailCalls + 1)
        expect(searchKanji).toHaveBeenCalledTimes(searchCalls)

        await act(async () => { pending.resolve(kanji('校')) })
        await screen.findByRole('heading', { name: 'HIỆU' })
        expect(document.querySelector('.related-kanji')).toBe(sidebar)
        expect(input().value).toBe('学校')
    })

    it('ignores a late Kanji response after another sibling was selected', async () => {
        const router = mount('/kanji/学?q=学校')
        await screen.findByRole('heading', { name: 'HỌC' })
        await screen.findByRole('link', { name: '校' })
        const pending = deferred<Kanji>()
        vi.mocked(getKanjiByLiteral).mockImplementation(async literal =>
            literal === '校' ? pending.promise : kanji(literal),
        )
        fireEvent.click(screen.getByRole('link', { name: '校' }))
        await screen.findByText('Đang tải Kanji...')
        fireEvent.click(screen.getByRole('link', { name: '学' }))
        await screen.findByRole('heading', { name: 'HỌC' })
        await act(async () => { pending.resolve(kanji('校')) })
        expect(screen.queryByRole('heading', { name: 'HIỆU' })).toBeNull()
        await expectDetail(router, '/kanji/学', '学校')
    })

    it('restores the committed query when a related Kanji is selected after editing a draft', async () => {
        const router = mount('/kanji/学?q=学校')
        await screen.findByRole('heading', { name: 'HỌC' })
        await screen.findByRole('link', { name: '校' })
        edit('水')
        fireEvent.click(screen.getByRole('link', { name: '校' }))
        await expectDetail(router, '/kanji/校', '学校')
        await screen.findByRole('heading', { name: 'HIỆU' })
        expect(vi.mocked(searchKanji).mock.calls.every(([q]) => q === '学校')).toBe(true)
    })

    it('resets an unsubmitted draft when the home link navigates to the same default page', async () => {
        const router = mount('/dictionary')
        edit('学校')
        fireEvent.click(screen.getByRole('link', { name: 'OhlaJapa — Trang chủ' }))
        await waitFor(() => expect(input().value).toBe(''))
        expect(router.state.location.pathname).toBe('/dictionary')
        expect(query(router)).toBeNull()
    })

    it('keeps switching and clearing correct under React StrictMode', async () => {
        const router = mount('/dictionary/1?q=漢字', true)
        await screen.findByRole('heading', { name: '漢字' })
        edit('学校')
        switchTab('kanji')
        await expectDetail(router, '/kanji/学', '学校')
        await screen.findByRole('heading', { name: 'HỌC' })
        edit('')
        switchTab('vocabulary')
        await waitFor(() => expect(router.state.location.pathname).toBe('/dictionary'))
        expect(input().value).toBe('')
    })
})

describe('Immediate search submission', () => {
    it.each(['enter','button'] as const)('searches the typed vocabulary via %s before suggestions arrive',async trigger=>{
        const router=mount('/dictionary')
        edit('学校')
        if(trigger==='enter')fireEvent.keyDown(input(),{key:'Enter'})
        else fireEvent.click(screen.getByRole('button',{name:'Tra cứu'}))
        await expectDetail(router,'/dictionary/2','学校')
        await screen.findByRole('heading',{name:'学校'})
        expect(screen.queryByRole('listbox')).toBeNull()
        expect(searchVocabulary).toHaveBeenCalledTimes(1)
    })
    it.each(['enter','button'] as const)('searches Kanji via %s without selecting a suggestion',async trigger=>{
        const router=mount('/kanji')
        edit('学')
        if(trigger==='enter')fireEvent.keyDown(input(),{key:'Enter'})
        else fireEvent.click(screen.getByRole('button',{name:'Tra cứu'}))
        await expectDetail(router,'/kanji/学','学')
        await screen.findByRole('heading',{name:'HỌC'})
    })
    it('submits the same query again from a detail page',async()=>{
        const router=mount('/dictionary/1?q=学校')
        await screen.findByRole('heading',{name:'漢字'})
        fireEvent.click(screen.getByRole('button',{name:'Tra cứu'}))
        await expectDetail(router,'/dictionary/2','学校')
    })
})

it('keeps the previous result in browser history when submitting with Enter',async()=>{
    const router=mount('/dictionary/1?q=漢字')
    await screen.findByRole('heading',{name:'漢字'})
    edit('学校');fireEvent.keyDown(input(),{key:'Enter'})
    await expectDetail(router,'/dictionary/2','学校')
    await act(async()=>{await router.navigate(-1)})
    await expectDetail(router,'/dictionary/1','漢字')
})
