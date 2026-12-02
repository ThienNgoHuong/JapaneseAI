import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import FlashcardProvider from '../src/components/FlashcardComposer'
import { FlashcardDeckPage } from '../src/pages/FlashcardPages'
import { deckCards, deleteCard } from '../src/api/flashcardsApi'
vi.mock('../src/api/flashcardsApi',async original=>({...await original<typeof import('../src/api/flashcardsApi')>(),deckCards:vi.fn(),deleteCard:vi.fn()}))
const card={id:'card-1',deckId:'deck-1',front:'日本',back:'Nhật Bản',reading:'にほん',example:'日本へ行く。',notes:'Ghi chú riêng',sourceKind:'manual' as const,version:'v1'}
beforeEach(()=>{vi.mocked(deckCards).mockResolvedValue({deck:{id:'deck-1',name:'Bộ riêng',description:'',cardCount:1,version:'v1',updatedAt:''},items:[card],offset:0,total:1,hasMore:false})})
afterEach(()=>{cleanup();vi.resetAllMocks()})
function mount(){render(<MemoryRouter initialEntries={['/flashcards/deck-1']}><FlashcardProvider><Routes><Route path="/flashcards/:id" element={<FlashcardDeckPage/>}/></Routes></FlashcardProvider></MemoryRouter>)}
it('opens full card content in a popup and restores focus with Escape',async()=>{
  mount();const trigger=await screen.findByRole('button',{name:'Xem thẻ'});trigger.focus();fireEvent.click(trigger)
  const popup=screen.getByRole('dialog',{name:'Chi tiết flashcard'})
  expect(within(popup).getByText('日本へ行く。')).toBeTruthy()
  expect(within(popup).getByText('Ghi chú riêng')).toBeTruthy()
  expect(document.body.style.overflow).toBe('hidden')
  fireEvent.keyDown(document,{key:'Escape'})
  expect(screen.queryByRole('dialog')).toBeNull();expect(document.activeElement).toBe(trigger)
})
it('requires popup confirmation and retains the dialog after a delete failure',async()=>{
  vi.mocked(deleteCard).mockRejectedValueOnce(new Error('Không xóa được thẻ.')).mockResolvedValue(undefined)
  mount();fireEvent.click(await screen.findByRole('button',{name:'Xóa thẻ'}))
  let popup=screen.getByRole('alertdialog',{name:'Xóa thẻ?'})
  expect(deleteCard).not.toHaveBeenCalled()
  fireEvent.click(within(popup).getByRole('button',{name:'Xóa thẻ này'}))
  expect(await within(popup).findByRole('alert')).toBeTruthy()
  fireEvent.click(within(popup).getByRole('button',{name:'Giữ lại'}))
  expect(screen.queryByRole('alertdialog')).toBeNull()
  fireEvent.click(screen.getByRole('button',{name:'Xóa thẻ'}));popup=screen.getByRole('alertdialog')
  fireEvent.click(within(popup).getByRole('button',{name:'Xóa thẻ này'}))
  await screen.findByRole('button',{name:'Xem thẻ'})
  expect(deleteCard).toHaveBeenLastCalledWith(card)
})
