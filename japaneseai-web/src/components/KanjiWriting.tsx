import { useState } from 'react'
import KanjiStudy from './KanjiStudy'
import WritingPractice from './WritingPractice'
import { translate as t, useUiLanguage } from '../i18n/language'

export default function KanjiWriting({selected,onSelect}:{selected:string;onSelect:(symbol:string)=>void}){
  useUiLanguage()
  const [items,setItems]=useState<string[]>([])
  const index=items.indexOf(selected)
  return <div className="writing-kanji-layout"><div><p className="writing-muted">{t('Chọn một chữ trong danh sách để luyện viết.')}</p><KanjiStudy onPractice={onSelect} practiceSymbol={selected} onPracticeItems={setItems}/></div><aside className="writing-kanji-panel">{selected?<WritingPractice key={selected} script="kanji" symbol={selected} onNext={items.length?()=>onSelect(items[(index+1)%items.length]):undefined}/>:<p>{t('Chọn một chữ để bắt đầu học hoặc luyện viết.')}</p>}</aside></div>
}
