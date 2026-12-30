import { StrictMode } from 'react'
import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../src/App'
import type { Kanji } from '../src/api/kanjiApi'
import type { Vocabulary } from '../src/api/vocabularyApi'

const vocabulary: Vocabulary = {
    id: 43414, word: '日本語', kanjiForms: ['日本語'], readings: ['にほんご'], jlptLevel: 5,
    senses: [{ order: 1, vietnameseMeanings: ['tiếng Nhật'], englishMeanings: [] }],
}

function kanji(literal: string): Kanji {
    return {
        literal, strokeCount: 1, grade: 1, jlptLevel: 5, frequency: 1,
        onReadings: [], kunReadings: [], nanoriReadings: [],
        englishMeanings: [], vietnameseMeanings: [], sinoVietnameseReadings: [literal],
    }
}

const fetchMock = vi.fn<typeof fetch>()

beforeEach(() => {
    vi.stubGlobal('fetch', fetchMock)
    fetchMock.mockReset()
    fetchMock.mockImplementation(async input => {
        const url = new URL(String(input), 'http://localhost')
        if (url.pathname.endsWith('.svg')) {
            return new Response('<svg xmlns="http://www.w3.org/2000/svg"><path id="kvg:065e5-s1" d="M0 0 L10 10" /></svg>')
        }
        const path = decodeURIComponent(url.pathname)
        let data: unknown
        if (path === '/api/vocabularies/search/v2') data = [vocabulary]
        else if (path === '/api/vocabularies/43414') data = vocabulary
        else if (path === '/api/kanji/search') data = Array.from(url.searchParams.get('q')!).map(kanji)
        else if (path.startsWith('/api/kanji/')) data = kanji(path.split('/').at(-1)!)
        else if (path.startsWith('/api/kanji-study/') && path.endsWith('/vocabulary')) data = { items: [], hasMore: false, offset: 0 }
        else if (path === '/api/example-sentences/search') data = []
        else throw new Error(`Unexpected GET: ${url}`)
        return new Response(JSON.stringify(data), { headers: { 'Content-Type': 'application/json' } })
    })
    Object.defineProperty(SVGElement.prototype, 'getTotalLength', { configurable: true, value: () => 100 })
})

afterEach(() => {
    cleanup()
    vi.unstubAllGlobals()
})

function mount(url: string) {
    const router = createMemoryRouter([{ path: '*', element: <App /> }], { initialEntries: [url] })
    render(<StrictMode><RouterProvider router={router} /></StrictMode>)
    return router
}

function requestCount(path: string, q?: string) {
    return fetchMock.mock.calls.filter(([input]) => {
        const url = new URL(String(input), 'http://localhost')
        return decodeURIComponent(url.pathname) === path && (q === undefined || url.searchParams.get('q') === q)
    }).length
}

describe('Actual GET counts under StrictMode (only fetch is mocked)', () => {
    it('fetches search, vocabulary and related Kanji once per URL without inline stroke controls', async () => {
        mount('/dictionary?q=日本語')
        await screen.findByRole('heading', { name: '日本語' }, { timeout: 5000 })
        await screen.findByRole('link', { name: '日' })
        expect(requestCount('/api/vocabularies/search/v2', '日本語')).toBe(1)
        expect(requestCount('/api/vocabularies/43414')).toBe(1)
        for (const literal of ['日', '本', '語']) {
            expect(requestCount(`/api/kanji/${literal}`)).toBe(1)
        }
        expect(requestCount('/api/example-sentences/search', '日本語')).toBe(1)

        expect(screen.queryByRole('button', { name: 'Xem thứ tự nét ▼' })).toBeNull()

    })

    it('shares Kanji details between the main card and sidebar, including sibling navigation', async () => {
        const router = mount('/kanji/学?q=学校')
        await screen.findByRole('heading', { name: '学' })
        await screen.findByRole('link', { name: '校' })
        await screen.findByRole('img', { name: 'Thứ tự viết nét chữ 学' })
        expect(screen.getByRole('link', { name: '学' }).getAttribute('aria-current')).toBe('page')
        expect(screen.queryByText(/Đang xem|Viewing/)).toBeNull()
        expect(screen.queryByText('Cấp lớp')).toBeNull()
        expect(screen.queryByText('Độ phổ biến')).toBeNull()
        expect(requestCount('/api/kanji/学')).toBe(1)
        expect(requestCount('/api/kanji/校')).toBe(1)
        expect(requestCount('/api/kanji/search', '学校')).toBe(1)

        fireEvent.click(screen.getByRole('link', { name: '校' }))
        await screen.findByRole('heading', { name: '校' })
        await screen.findByRole('img', { name: 'Thứ tự viết nét chữ 校' })
        expect(screen.getByRole('link', { name: '校' }).getAttribute('aria-current')).toBe('page')
        expect(screen.getByRole('link', { name: '学' }).getAttribute('aria-current')).toBeNull()
        expect(requestCount('/api/kanji/校')).toBe(1)
        await act(async () => { await router.navigate(-1) })
        await screen.findByRole('heading', { name: '学' })
        await screen.findByRole('img', { name: 'Thứ tự viết nét chữ 学' })
        expect(requestCount('/api/kanji/学')).toBe(1)

        // Let any deferred cleanup/aborts run before asserting the complete list.
        await waitFor(() => expect(fetchMock.mock.calls.length).toBe(9))
        const counts = new Map<string, number>()
        for (const [url] of fetchMock.mock.calls) counts.set(String(url), (counts.get(String(url)) ?? 0) + 1)
        expect([...counts.values()].every(count => count === 1)).toBe(true)
    })
})
