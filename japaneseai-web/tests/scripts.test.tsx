import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import ScriptsPage from '../src/pages/ScriptsPages'
import { kanaPage, type KanaPage } from '../src/api/scriptsApi'

vi.mock('../src/api/scriptsApi', () => ({ kanaPage: vi.fn() }))
vi.mock('../src/api/kanaStrokeApi', () => ({ getKanaStrokes: async (symbol: string) => ({ symbol, viewBox:'0 0 1024 1024', strokes:[{segments:[{outline:'M0 0L10 10Z',median:'M0 0L10 10'}]}] }) }))
const audio={id:1,url:'/api/scripts/audio/1?v=hash',duration:2,author:'Speaker',sourceUrl:'https://commons.wikimedia.org/wiki/File:Test.ogg',license:'Public domain',licenseUrl:'https://commons.wikimedia.org/wiki/Commons:Public_domain'}
const data:KanaPage={script:'hiragana',items:[
  {id:1,symbol:'あ',soundKey:'a',romaji:'a',group:'basic',row:'vowels',rowOrder:0,column:0,note:'',audio},
  {id:2,symbol:'い',soundKey:'i',romaji:'i',group:'basic',row:'vowels',rowOrder:0,column:1,note:'',audio:{...audio,id:2,url:'/api/scripts/audio/2?v=hash'}},
  {id:3,symbol:'が',soundKey:'ga',romaji:'ga',group:'voiced',row:'g',rowOrder:11,column:0,note:'',audio:{...audio,id:3}},
]}
beforeEach(()=>{
  vi.mocked(kanaPage).mockResolvedValue(data)
  vi.spyOn(HTMLMediaElement.prototype,'play').mockResolvedValue()
  vi.spyOn(HTMLMediaElement.prototype,'pause').mockImplementation(()=>{})
  vi.spyOn(HTMLMediaElement.prototype,'load').mockImplementation(()=>{})
})
afterEach(()=>{cleanup();vi.restoreAllMocks();vi.resetAllMocks()})
function mount(url='/scripts/hiragana'){
  render(<MemoryRouter initialEntries={[url]}><Routes><Route path="/scripts/:script" element={<ScriptsPage/>}/></Routes></MemoryRouter>)
}
it('loads kana without autoplay and plays a local file on user click',async()=>{
  mount();await screen.findByRole('button',{name:'あ · a · Xem chữ'})
  expect(HTMLMediaElement.prototype.play).not.toHaveBeenCalled()
  fireEvent.click(screen.getByRole('button',{name:'い · i · Xem chữ'}))
  expect(HTMLMediaElement.prototype.play).not.toHaveBeenCalled()
  fireEvent.click(screen.getByRole('button',{name:'Nghe âm い'}))
  await waitFor(()=>expect(HTMLMediaElement.prototype.play).toHaveBeenCalledTimes(1))
  expect(document.querySelector('audio')?.getAttribute('src')).toBe('/api/scripts/audio/2?v=hash')
  expect(screen.getByRole('button',{name:'い · i · Xem chữ'}).getAttribute('aria-pressed')).toBe('true')
})
it('switches sound groups and can hide romaji',async()=>{
  mount();await screen.findByRole('button',{name:'あ · a · Xem chữ'})
  fireEvent.click(screen.getByRole('button',{name:/Âm đục/}))
  expect(screen.getByRole('button',{name:'が · ga · Xem chữ'})).toBeTruthy()
  expect(screen.queryByRole('button',{name:'あ · a · Xem chữ'})).toBeNull()
  fireEvent.click(screen.getByRole('button',{name:'Ẩn romaji'}))
  expect(document.querySelector('.kana-tile .kana-romaji')).toBeNull()
})
it('shows a usable error when playback fails',async()=>{
  vi.mocked(HTMLMediaElement.prototype.play).mockRejectedValueOnce(new Error('Decode error'))
  mount();await screen.findByRole('button',{name:'あ · a · Xem chữ'})
  fireEvent.click(screen.getByRole('button',{name:'Nghe âm あ'}))
  await screen.findByRole('alert')
  expect(screen.getByRole('button',{name:'Nghe phát âm'}).hasAttribute('disabled')).toBe(false)
})
it('shows attribution and stops playback on unmount',async()=>{
  const page=render(<MemoryRouter initialEntries={['/scripts/hiragana']}><Routes><Route path="/scripts/:script" element={<ScriptsPage/>}/></Routes></MemoryRouter>)
  await screen.findByRole('button',{name:'あ · a · Xem chữ'})
  fireEvent.click(screen.getByRole('button',{name:'あ · a · Xem chữ'}))
  expect(screen.getByRole('link',{name:'Wikimedia Commons ↗',hidden:true}).getAttribute('href')).toContain('commons.wikimedia.org')
  page.unmount();expect(HTMLMediaElement.prototype.pause).toHaveBeenCalled()
})
it('keeps the Kanji study route separate from the dictionary',async()=>{
  mount('/scripts/kanji')
  expect(screen.getByRole('link',{name:'Mở từ điển Kanji ↗'}).getAttribute('href')).toBe('/kanji')
  expect(kanaPage).not.toHaveBeenCalled()
})
it('retries after a request failure',async()=>{
  vi.mocked(kanaPage).mockRejectedValueOnce(new Error('Unavailable'))
  mount();await screen.findByRole('alert')
  fireEvent.click(screen.getByRole('button',{name:'Thử lại'}))
  await screen.findByRole('button',{name:'あ · a · Xem chữ'})
})

it('clears the previous sound when selecting a kana whose audio is pending',async()=>{
  vi.mocked(kanaPage).mockResolvedValue({...data,items:[...data.items,{...data.items[0],id:4,symbol:'お',romaji:'o',soundKey:'o',column:4,audio:null}]})
  mount();await screen.findByRole('button',{name:'あ · a · Xem chữ'})
  fireEvent.click(screen.getByRole('button',{name:'Nghe âm あ'}))
  await waitFor(()=>expect(HTMLMediaElement.prototype.play).toHaveBeenCalledTimes(1))
  fireEvent.click(screen.getByRole('button',{name:'お · o · Xem chữ'}))
  expect(document.querySelector('audio')?.hasAttribute('src')).toBe(false)
  expect(screen.getByRole('button',{name:'Nghe phát âm'}).hasAttribute('disabled')).toBe(true)
})

it.each(['hiragana','katakana'])('plays %s from a speaker icon without showing native playback controls',async script=>{
  mount(`/scripts/${script}`)
  fireEvent.click(await screen.findByRole('button',{name:'あ · a · Xem chữ'}))
  const speaker=await screen.findByRole('button',{name:'Nghe phát âm'})
  const player=document.querySelector('audio')
  expect(player?.hasAttribute('controls')).toBe(false)
  expect(player?.hidden).toBe(true)
  expect(speaker.querySelector('svg')).toBeTruthy()
  expect(speaker.textContent).toBe('')
  expect(HTMLMediaElement.prototype.play).not.toHaveBeenCalled()
  fireEvent.click(speaker)
  await waitFor(()=>expect(HTMLMediaElement.prototype.play).toHaveBeenCalledTimes(1))
  expect(player?.getAttribute('src')).toBe('/api/scripts/audio/1?v=hash')
})

it('starts with no selection and selecting a letter does not load audio',async()=>{mount();const tile=await screen.findByRole('button',{name:'あ · a · Xem chữ'});expect(document.querySelector('.kana-tile.is-selected')).toBeNull();expect(screen.queryByRole('button',{name:'Nghe phát âm'})).toBeNull();fireEvent.click(tile);expect(tile.getAttribute('aria-pressed')).toBe('true');expect(HTMLMediaElement.prototype.play).not.toHaveBeenCalled();expect(document.querySelector('audio')?.hasAttribute('src')).toBe(false);expect(screen.queryByText('Đang tải audio…')).toBeNull()})
