import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { afterEach, expect, it } from 'vitest'
import App from '../src/App'

afterEach(cleanup)

function mount(path: string) {
  const router = createMemoryRouter([{ path: '*', element: <App /> }], { initialEntries: [path] })
  render(<RouterProvider router={router} />)
  return router
}

it.each(['grammars', 'readings', 'quiz'])('opens the %s section with active navigation and a sample profile', async section => {
  mount('/' + section)
  const title = section[0].toUpperCase() + section.slice(1)
  expect(await screen.findByRole('heading', { name: section === 'readings' ? /Readings/ : title })).toBeTruthy()
  const nav = screen.getByRole('navigation', { name: 'Điều hướng chính' })
  expect(within(nav).getByRole('link', { name: title }).getAttribute('aria-current')).toBe('page')
  expect(nav.querySelectorAll('.sidebar-link')).toHaveLength(5)
  if (section !== 'readings') expect(screen.queryByRole('combobox')).toBeNull()
  expect(screen.getByText('Minh Anh')).toBeTruthy()
  expect(screen.getByRole('main').id).toBe('main-content')
})

it.each(['/dictionary', '/kanji'])('keeps Search active for %s', async path => {
  mount(path)
  const nav = screen.getByRole('navigation', { name: 'Điều hướng chính' })
  expect(within(nav).getByRole('link', { name: 'Search' }).getAttribute('aria-current')).toBe('page')
  expect(screen.getByRole('combobox', { name: 'Nhập từ cần tra cứu' })).toBeTruthy()
})

it('supports opening the menu, Escape, focus restoration and route selection', async () => {
  const router = mount('/grammars')
  const toggle = screen.getByRole('button', { name: 'Mở menu' })
  fireEvent.click(toggle)
  expect(screen.getByRole('dialog', { name: 'Menu điều hướng' })).toBeTruthy()
  expect(document.activeElement).toBe(screen.getByRole('button', { name: 'Đóng menu' }))
  expect(document.body.style.overflow).toBe('hidden')
  fireEvent.keyDown(document, { key: 'Escape' })
  expect(screen.queryByRole('dialog')).toBeNull()
  expect(document.body.style.overflow).toBe('')
  expect(document.activeElement).toBe(toggle)
  fireEvent.click(toggle)
  fireEvent.click(within(screen.getByRole('navigation', { name: 'Điều hướng chính' })).getByRole('link', { name: 'Quiz' }))
  await screen.findByRole('heading', { name: 'Quiz' })
  expect(router.state.location.pathname).toBe('/quiz')
  expect(screen.queryByRole('dialog')).toBeNull()
  expect(document.body.style.overflow).toBe('')
})

it('expands Reading sources and navigates to the selected source', async () => {
  const router = mount('/quiz')
  const toggle = screen.getByRole('button', { name: 'Nguồn bài đọc' })
  expect(toggle.getAttribute('aria-expanded')).toBe('false')
  fireEvent.click(toggle)
  expect(toggle.getAttribute('aria-expanded')).toBe('true')
  fireEvent.click(screen.getByRole('link', { name: 'Aozora Bunko' }))
  await screen.findByRole('heading', { name: /Readings/ })
  expect(router.state.location.pathname).toBe('/readings')
  expect(router.state.location.search).toBe('?source=aozora')
  expect(within(screen.getByRole('list', { name: 'Các nguồn bài đọc' })).getByRole('link', { name: 'Aozora Bunko' }).getAttribute('aria-current')).toBe('page')
  fireEvent.click(toggle)
  expect(screen.queryByRole('list', { name: 'Các nguồn bài đọc' })).toBeNull()
})
