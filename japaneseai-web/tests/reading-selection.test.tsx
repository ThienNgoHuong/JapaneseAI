import { afterEach, expect, it } from 'vitest'
import { cleanup, render } from '@testing-library/react'
import { selectedReadingText, readingSelectionContext } from '../src/components/readingSelection'
afterEach(cleanup)
function fixture(){
  const {container}=render(<p>前の文。<ruby>日本<rp>（</rp><rt>にほん</rt><rp>）</rp></ruby>の<ruby>学校<rt>がっこう</rt></ruby>です。次の文。</p>)
  const rubies=container.querySelectorAll('ruby')
  return {container,japan:rubies[0].firstChild!,japanReading:rubies[0].querySelector('rt')!.firstChild!,school:rubies[1].firstChild!,schoolReading:rubies[1].querySelector('rt')!.firstChild!}
}
it('excludes a partial annotation at the end of a selection',()=>{
  const f=fixture();const r=document.createRange();r.setStart(f.japan,0);r.setEnd(f.japanReading,2)
  expect(selectedReadingText(r)).toBe('日本')
  expect(readingSelectionContext(r)).toBe('日本の学校です。')
})
it('excludes a partial annotation at the beginning without dropping selected base text',()=>{
  const f=fixture();const r=document.createRange();r.setStart(f.japanReading,1);r.setEnd(f.school,2)
  expect(selectedReadingText(r)).toBe('の学校')
  expect(readingSelectionContext(r)).toBe('日本の学校です。')
})
it('excludes annotations at both boundaries and fallback parentheses',()=>{
  const f=fixture();const r=document.createRange();r.setStart(f.japanReading,1);r.setEnd(f.schoolReading,2)
  expect(selectedReadingText(r)).toBe('の学校')
})
it('does not treat annotation-only selection as a word',()=>{
  const f=fixture();const r=document.createRange();r.setStart(f.japanReading,1);r.setEnd(f.japanReading,3)
  expect(selectedReadingText(r)).toBe('')
})
it('preserves exactly the selected part of base text',()=>{
  const f=fixture();const r=document.createRange();r.setStart(f.japan,1);r.setEnd(f.school,1)
  expect(selectedReadingText(r)).toBe('本の学')
})
it('keeps sentence offsets correct for decomposed Unicode and repeated words',()=>{
  const {container}=render(<p>がく。<ruby>学校<rt>がっこう</rt></ruby>です。別の学校。</p>)
  const r=document.createRange();r.selectNodeContents(container.querySelector('ruby')!)
  expect(readingSelectionContext(r)).toBe('学校です。')
})
