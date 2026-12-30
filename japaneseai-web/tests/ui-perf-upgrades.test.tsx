import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import ActionButton from '../src/components/ActionButton'
import ActionIcon from '../src/components/ActionIcon'
import LoadingSpinner from '../src/components/LoadingSpinner'
import { SkeletonBoard, SkeletonCardGrid, SkeletonDashboard, SkeletonDetail, SkeletonRows, SkeletonTable } from '../src/components/LoadingSkeleton'
import RelatedKanji from '../src/components/RelatedKanji'
import { useLearning } from '../src/components/useLearning'
import { DokkaiLibraryPage } from '../src/pages/DokkaiPages'
import * as learningApi from '../src/api/learningApi'
import { resetCsrf } from '../src/api/authApi'
import { setLanguage } from '../src/i18n/language'

beforeEach(() => {
  setLanguage('vi')
})

afterEach(() => {
  cleanup()
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  resetCsrf()
})

describe('Icons, buttons and loading states', () => {
  it('renders a spinning pending indicator on ActionButton and blocks clicks while pending', () => {
    const onClick = vi.fn()
    render(<ActionButton icon="save" pending onClick={onClick}>Đang lưu…</ActionButton>)
    const btn = screen.getByRole('button', { name: 'Đang lưu…' }) as HTMLButtonElement
    expect(btn.disabled).toBe(true)
    expect(btn.getAttribute('aria-busy')).toBe('true')
    expect(btn.querySelector('.is-spinning')).toBeTruthy()
    fireEvent.click(btn)
    expect(onClick).not.toHaveBeenCalled()
  })

  it('renders calligraphic scripts icon as pure SVG paths without font-dependent text nodes', () => {
    const { container } = render(<ActionIcon name="scripts" size={20} />)
    const svg = container.querySelector('svg')
    expect(svg).toBeTruthy()
    expect(svg?.querySelector('text')).toBeNull()
    expect(svg?.querySelectorAll('path').length).toBeGreaterThan(0)
  })

  it('renders visible label in LoadingSpinner and accessible status roles across all Skeleton variants', () => {
    const { rerender } = render(<LoadingSpinner variant="page" label="Đang tải dữ liệu…" />)
    expect(screen.getByRole('status').textContent).toContain('Đang tải dữ liệu…')

    rerender(
      <>
        <SkeletonCardGrid columns={3} count={2} label="Lưới thẻ" />
        <SkeletonDetail hasSidebar label="Chi tiết" />
        <SkeletonDashboard label="Bảng điều khiển" />
        <SkeletonTable rows={2} columns={3} label="Bảng" />
        <SkeletonRows rows={2} label="Danh sách" />
        <SkeletonBoard tiles={4} label="Bảng chữ" />
      </>
    )
    const statuses = screen.getAllByRole('status')
    expect(statuses).toHaveLength(6)
    expect(statuses.every(el => el.getAttribute('aria-busy') === 'true')).toBe(true)
  })
})

describe('useLearning deduplication and keepPreviousData', () => {
  function Probe({ path }: { path: string }) {
    const { data, loading, refreshing } = useLearning<{ label: string }>(path)
    return (
      <div>
        <span data-testid="loading">{String(loading)}</span>
        <span data-testid="refreshing">{String(refreshing)}</span>
        <span data-testid="value">{data?.label ?? 'empty'}</span>
      </div>
    )
  }

  it('deduplicates concurrent identical GETs and preserves previous data while refreshing', async () => {
    let resolveFirst: (v: { label: string }) => void = () => {}
    let resolveSecond: (v: { label: string }) => void = () => {}
    const spy = vi.spyOn(learningApi, 'learningRequest').mockImplementation((path) => {
      if (path === 'me/test?p=1') return new Promise(res => { resolveFirst = res })
      return new Promise(res => { resolveSecond = res })
    })

    const { rerender } = render(
      <>
        <Probe path="me/test?p=1" />
        <Probe path="me/test?p=1" />
      </>
    )
    await waitFor(() => expect(spy).toHaveBeenCalledTimes(1))

    await act(async () => { resolveFirst({ label: 'page-1' }) })
    await waitFor(() => expect(screen.getAllByTestId('value')[0].textContent).toBe('page-1'))

    rerender(<Probe path="me/test?p=2" />)
    expect(screen.getByTestId('loading').textContent).toBe('false')
    expect(screen.getByTestId('refreshing').textContent).toBe('true')
    expect(screen.getByTestId('value').textContent).toBe('page-1')
    await waitFor(() => expect(spy).toHaveBeenCalledTimes(2))

    await act(async () => { resolveSecond({ label: 'page-2' }) })
    await waitFor(() => expect(screen.getByTestId('value').textContent).toBe('page-2'))
    expect(screen.getByTestId('refreshing').textContent).toBe('false')
  })
})

describe('DokkaiLibraryPage smart polling and safe user errors', () => {
  it('does not poll in the background when there are no active jobs', async () => {
    const spy = vi.spyOn(learningApi, 'learningRequest').mockImplementation(async path =>
      path.endsWith('/quota')
        ? { limit: 3, used: 0, reserved: 0, resetsAt: '2026-12-10T00:00:00+07:00', exempt: false }
        : []
    )
    vi.useFakeTimers()
    render(<MemoryRouter><DokkaiLibraryPage /></MemoryRouter>)
    await act(async () => { await Promise.resolve(); await Promise.resolve() })
    expect(spy).toHaveBeenCalledTimes(3) // initial articles + jobs + quota

    await act(async () => { await vi.advanceTimersByTimeAsync(20000) })
    expect(spy).toHaveBeenCalledTimes(3) // zero background polls!
  })

  it('polls only while an active job exists and tab is visible', async () => {
    const spy = vi.spyOn(learningApi, 'learningRequest').mockImplementation(async path => {
      if (path.endsWith('/quota')) return { limit: 3, used: 0, reserved: 1, resetsAt: '2026-12-10T00:00:00+07:00', exempt: false }
      if (path.endsWith('/jobs')) return [{ id: 'j1', level: 3, kind: 'short', topic: 'Travel', status: 'Running', calls: 1, error: '' }]
      return []
    })
    vi.useFakeTimers()
    Object.defineProperty(document, 'visibilityState', { configurable: true, value: 'visible' })
    render(<MemoryRouter><DokkaiLibraryPage /></MemoryRouter>)
    await act(async () => { await Promise.resolve(); await Promise.resolve() })
    const initialCalls = spy.mock.calls.length

    await act(async () => { await vi.advanceTimersByTimeAsync(5000) })
    expect(spy.mock.calls.length).toBeGreaterThan(initialCalls)

    const afterVisible = spy.mock.calls.length
    Object.defineProperty(document, 'visibilityState', { configurable: true, value: 'hidden' })
    await act(async () => { await vi.advanceTimersByTimeAsync(15000) })
    expect(spy.mock.calls.length).toBe(afterVisible)
  })

  it('displays localized business error messages such as daily limit inside the error popup', async () => {
    vi.spyOn(learningApi, 'learningRequest').mockImplementation(async (path, method) => {
      if (method === 'POST') throw new Error('Daily generation limit reached.')
      if (path.endsWith('/quota')) return { limit: 3, used: 0, reserved: 0, resetsAt: '2026-12-10T00:00:00+07:00', exempt: false }
      return []
    })
    render(<MemoryRouter><DokkaiLibraryPage /></MemoryRouter>)
    await screen.findByText(/Thư viện của tôi/)
    fireEvent.click(screen.getByRole('button', { name: 'Tạo bài AI' }))
    await screen.findByText('Bạn đã dùng hết lượt tạo bài hôm nay.')
  })
})

describe('authApi resilience and RelatedKanji partial failure handling', () => {
  it('auto-refreshes CSRF token once on 400 CSRF error and does not fire auth-expired for external 401', async () => {
    const realAuth = await vi.importActual<typeof import('../src/api/authApi')>('../src/api/authApi')
    realAuth.resetCsrf()
    let csrfCalls = 0
    let postCalls = 0
    const fetchMock = vi.fn<typeof fetch>(async (input) => {
      const url = String(input)
      if (url === '/api/auth/csrf') {
        csrfCalls++
        return new Response(JSON.stringify({ token: 'tok-' + csrfCalls }), { status: 200, headers: { 'Content-Type': 'application/json' } })
      }
      if (url === '/api/test-write') {
        postCalls++
        if (postCalls === 1) {
          return new Response(JSON.stringify({ message: 'Phiên bảo mật không hợp lệ. Hãy tải lại trang rồi thử lại.' }), { status: 400, headers: { 'Content-Type': 'application/json' } })
        }
        return new Response(JSON.stringify({ ok: true }), { status: 200, headers: { 'Content-Type': 'application/json' } })
      }
      if (url.startsWith('https://cdn.example.test/')) {
        return new Response('Unauthorized', { status: 401 })
      }
      return new Response('{}', { status: 200 })
    })
    vi.stubGlobal('fetch', fetchMock)

    const expiredListener = vi.fn()
    window.addEventListener('auth-expired', expiredListener)
    try {
      const writeRes = await realAuth.secureFetch('/api/test-write', { method: 'POST', body: JSON.stringify({ a: 1 }) })
      expect(writeRes.status).toBe(200)
      expect(csrfCalls).toBe(2)
      expect(postCalls).toBe(2)

      const cdnRes = await realAuth.secureFetch('https://cdn.example.test/file.svg')
      expect(cdnRes.status).toBe(401)
      expect(expiredListener).not.toHaveBeenCalled()
    } finally {
      window.removeEventListener('auth-expired', expiredListener)
      realAuth.resetCsrf()
    }
  })

  it('renders available Kanji in RelatedKanji even when one Kanji returns 404', async () => {
    const fetchMock = vi.fn<typeof fetch>(async (input) => {
      const url = decodeURIComponent(String(input))
      if (url.includes('/api/kanji/日')) {
        return new Response(JSON.stringify({
          literal: '日', strokeCount: 4, grade: 1, jlptLevel: 5, frequency: 1,
          onReadings: ['ニチ'], kunReadings: ['ひ'], nanoriReadings: [],
          englishMeanings: ['day'], vietnameseMeanings: ['ngày'], sinoVietnameseReadings: ['NHẬT'],
        }), { status: 200, headers: { 'Content-Type': 'application/json' } })
      }
      return new Response(JSON.stringify({ message: 'Kanji not found.' }), { status: 404 })
    })
    vi.stubGlobal('fetch', fetchMock)

    render(<MemoryRouter><RelatedKanji word="日𠮟" /></MemoryRouter>)
    await screen.findByRole('link', { name: '日' })
    expect(screen.queryByRole('alert')).toBeNull()
  })
})
