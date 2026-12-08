import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, expect, it } from 'vitest'
import { MeaningLanguageProvider, MeaningLanguageSelect, selectMeanings, useMeaningLanguage } from '../src/components/MeaningLanguage'
afterEach(() => {cleanup(); localStorage.clear()})
it('selects one language, ignores blanks, and falls back per sense', () => {
  expect(selectMeanings({vietnameseMeanings:['ngày'],englishMeanings:['day']},'en')).toEqual(['day'])
  expect(selectMeanings({vietnameseMeanings:['  '],englishMeanings:['day']},'vi')).toEqual(['day'])
  expect(selectMeanings({vietnameseMeanings:['ngày'],englishMeanings:[]},'en')).toEqual(['ngày'])
  expect(selectMeanings({vietnameseMeanings:[],englishMeanings:[]},'en')).toEqual([])
})
function Preview() {const meanings=useMeaningLanguage(); return <p>{meanings({vietnameseMeanings:['ngày'],englishMeanings:['day']}).join('; ')}</p>}
it('updates immediately and restores the preference after remount', () => {
  const tree=<MeaningLanguageProvider><MeaningLanguageSelect/><Preview/></MeaningLanguageProvider>
  const view=render(tree); expect(screen.getByText('ngày')).toBeTruthy()
  fireEvent.click(screen.getByRole('button',{name:'Ngôn ngữ'}));fireEvent.click(screen.getByRole('option',{name:'English'}))
  expect(screen.queryByText('ngày')).toBeNull();expect(screen.getByText('day')).toBeTruthy()
  view.unmount();render(tree);expect(screen.getByText('day')).toBeTruthy()
})
