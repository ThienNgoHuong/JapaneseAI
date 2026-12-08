import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, expect, it, vi } from 'vitest'
import EmptySectionPage from '../src/pages/EmptySectionPage'
import PageFeedback from '../src/components/PageFeedback'
import LoadingSpinner from '../src/components/LoadingSpinner'
afterEach(cleanup)
it('explains the pending quiz and links to real study features',()=>{
  render(<MemoryRouter><EmptySectionPage title="Quiz"/></MemoryRouter>)
  expect(screen.getByRole('heading',{level:1,name:'Bài kiểm tra'})).toBeTruthy()
  expect(screen.getByRole('link',{name:'Tra cứu từ vựng'}).getAttribute('href')).toBe('/dictionary')
  expect(screen.getByRole('link',{name:'Flashcards của tôi'}).getAttribute('href')).toBe('/flashcards')
})
it('announces a failure and lets the user retry without navigation',()=>{
  const retry=vi.fn();render(<PageFeedback headingLevel={1} title="Không tải được nội dung" description="Không tải được bài học." onRetry={retry}/>)
  expect(screen.getByRole('alert')).toBeTruthy();expect(screen.getByRole('heading',{level:1})).toBeTruthy()
  fireEvent.click(screen.getByRole('button',{name:'Thử lại'}));expect(retry).toHaveBeenCalledOnce()
})
it('keeps loading feedback available as one atomic status',()=>{
  render(<LoadingSpinner label="Đang tải bài đọc…"/>)
  expect(screen.getByRole('status').getAttribute('aria-atomic')).toBe('true')
  expect(screen.getByText('Đang tải bài đọc…')).toBeTruthy()
})
