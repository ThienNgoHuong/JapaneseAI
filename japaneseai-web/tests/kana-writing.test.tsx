import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import KanaStrokeOrder from '../src/components/KanaStrokeOrder'
import { getKanaStrokes, type KanaStrokeData } from '../src/api/kanaStrokeApi'
vi.mock('../src/api/kanaStrokeApi', () => ({ getKanaStrokes: vi.fn() }))
const segment = { outline:'M0 0L10 10Z', median:'M0 0L10 10' }
const data: KanaStrokeData = { symbol:'あ',viewBox:'0 0 1024 1024',strokes:[{segments:[segment]},{segments:[segment]},{segments:[segment,segment]}] }
let frames: Map<number, FrameRequestCallback>
let frameId: number
beforeEach(() => {
  vi.resetAllMocks(); frames=new Map();frameId=0
  vi.mocked(getKanaStrokes).mockImplementation(async symbol=>({...data,symbol}))
  vi.stubGlobal('requestAnimationFrame',vi.fn((callback:FrameRequestCallback)=>{const id=++frameId;frames.set(id,callback);return id}))
  vi.stubGlobal('cancelAnimationFrame',vi.fn((id:number)=>{frames.delete(id)}))
  vi.stubGlobal('matchMedia',vi.fn(()=>({matches:false})))
})
afterEach(()=>{cleanup();vi.unstubAllGlobals()})
function tick(time:number){act(()=>{const callbacks=[...frames.values()];frames.clear();callbacks.forEach(callback=>callback(time))})}

it('automatically writes at 1x and groups split shapes into one stroke',async()=>{
  render(<KanaStrokeOrder symbol="あ" />)
  await screen.findByRole('img',{name:'Thứ tự viết あ: 3 nét'})
  expect(document.querySelectorAll('.kana-writing-ink')).toHaveLength(4)
  await waitFor(()=>expect(frames.size).toBe(1))
  tick(0);tick(1000)
  expect(document.querySelector('.kana-writing-progress')).toBeNull()
  const paths=document.querySelectorAll('.kana-writing-ink')
  expect(paths[0].getAttribute('stroke-dashoffset')).toBe('0')
  expect(paths[1].getAttribute('stroke-dashoffset')).toBe('3339')
  tick(3000)
  expect(paths[2].getAttribute('stroke-dashoffset')).toBe('0')
  expect(paths[3].getAttribute('stroke-dashoffset')).toBe('0')
  expect(frames.size).toBe(0)
  expect(screen.queryByRole('combobox')).toBeNull()
  expect(screen.queryByRole('button',{name:'Nét tiếp theo'})).toBeNull()
})
it('replays from the corner icon and automatically restarts for a newly selected character',async()=>{
  const page=render(<KanaStrokeOrder symbol="あ" />)
  await screen.findByRole('img',{name:'Thứ tự viết あ: 3 nét'})
  await waitFor(()=>expect(frames.size).toBe(1))
  tick(0);tick(3000)
  const replay=screen.getByRole('button',{name:'Viết lại thứ tự nét'})
  expect(replay.closest('.kana-writing-frame')).toBeTruthy()
  expect(replay.textContent).toBe('')
  fireEvent.click(replay)
  expect(document.querySelector('.kana-writing-progress')).toBeNull();expect(frames.size).toBe(1)
  tick(0);tick(500)
  expect(document.querySelector('.kana-writing-ink')?.getAttribute('stroke-dashoffset')).not.toBe('3339')
  page.rerender(<KanaStrokeOrder symbol="ア" />)
  await screen.findByRole('img',{name:'Thứ tự viết ア: 3 nét'})
  expect(document.querySelector('.kana-writing-progress')).toBeNull();expect(frames.size).toBe(1)
  page.unmount();expect(frames.size).toBe(0)
})
it('supports reduced motion, source attribution and retry after failure',async()=>{
  vi.stubGlobal('matchMedia',()=>({matches:true}))
  vi.mocked(getKanaStrokes).mockRejectedValueOnce(new Error('Unavailable'))
  render(<KanaStrokeOrder symbol="あ" />);await screen.findByRole('alert')
  fireEvent.click(screen.getByRole('button',{name:'Tải lại cách viết'}));await screen.findByRole('img',{name:'Thứ tự viết あ: 3 nét'})
  fireEvent.click(screen.getByRole('button',{name:'Viết lại thứ tự nét'}))
  expect(document.querySelector('.kana-writing-progress')).toBeNull();expect(requestAnimationFrame).not.toHaveBeenCalled()
  expect(screen.getByRole('link',{name:'SVG nguồn ↗',hidden:true}).getAttribute('href')).toBe('/kana-strokes/original/12354.svg')
})
it('ignores a stale load when a different Kana is selected',async()=>{
  let finish:((value:KanaStrokeData)=>void)|undefined
  vi.mocked(getKanaStrokes).mockImplementationOnce(()=>new Promise(resolve=>{finish=resolve}))
  const page=render(<KanaStrokeOrder symbol="あ" />)
  page.rerender(<KanaStrokeOrder symbol="イ" />)
  await screen.findByRole('img',{name:'Thứ tự viết イ: 3 nét'})
  await act(async()=>{finish?.(data)})
  await waitFor(()=>expect(screen.queryByRole('img',{name:'Thứ tự viết あ: 3 nét'})).toBeNull())
})
