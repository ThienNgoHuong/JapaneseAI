import { useEffect, useRef, useState, type ReactNode } from 'react'
import { setLanguage, syncStoredLanguage, translate as t, useUiLanguage, type Language } from '../i18n/language'
import ActionIcon from './ActionIcon'

// eslint-disable-next-line react-refresh/only-export-components
export function selectMeanings(item: {vietnameseMeanings: string[]; englishMeanings: string[]}, language: Language) {
  const vi = item.vietnameseMeanings.filter(value => value.trim())
  const en = item.englishMeanings.filter(value => value.trim())
  const preferred = language === 'vi' ? vi : en
  return preferred.length ? preferred : language === 'vi' ? en : vi
}
export function MeaningLanguageProvider({children}: {children: ReactNode}) {
  const language = useUiLanguage()
  useEffect(() => {
    document.documentElement.lang = language
    document.title = t('OhlaJapa · Học tiếng Nhật mỗi ngày')
  }, [language])
  useEffect(() => {
    const changed = (event: StorageEvent) => {if(event.key === 'ohlajapa.meaning-language' || event.key === null) syncStoredLanguage()}
    window.addEventListener('storage', changed)
    return () => window.removeEventListener('storage', changed)
  }, [])
  return children
}
// eslint-disable-next-line react-refresh/only-export-components
export function useMeaningLanguage() {const language = useUiLanguage(); return (item: {vietnameseMeanings: string[]; englishMeanings: string[]}) => selectMeanings(item, language)}
export function MeaningLanguageSelect() {
  const language = useUiLanguage()
  const [open, setOpen] = useState(false)
  const root = useRef<HTMLDivElement>(null)
  const trigger = useRef<HTMLButtonElement>(null)
  const options = [{value:'vi' as const,label:'Tiếng Việt',flag:'vn'}, {value:'en' as const,label:'English',flag:'gb'}]
  const selected = options.find(option => option.value === language)!
  useEffect(() => {
    const outside = (event:PointerEvent) => {if(!root.current?.contains(event.target as Node)) setOpen(false)}
    document.addEventListener('pointerdown',outside)
    return () => document.removeEventListener('pointerdown',outside)
  },[])
  useEffect(() => {if(open) root.current?.querySelector<HTMLButtonElement>('[aria-selected="true"]')?.focus()},[open])
  function choose(value:Language){setLanguage(value);setOpen(false);trigger.current?.focus()}
  return <div className="meaning-language" ref={root} onKeyDown={event=>{
    if(event.key==='Escape'){setOpen(false);trigger.current?.focus()}
    if(event.key==='ArrowDown'||event.key==='ArrowUp'){
      event.preventDefault()
      if(!open){setOpen(true);return}
      const buttons=Array.from(root.current!.querySelectorAll<HTMLButtonElement>('[role="option"]'))
      const index=buttons.indexOf(document.activeElement as HTMLButtonElement)
      buttons[(index+(event.key==='ArrowDown'?1:-1)+buttons.length)%buttons.length]?.focus()
    }
    if(event.key==='Tab')setOpen(false)
  }}>
    <span className="language-label">{language==='vi'?'Ngôn ngữ':'Language'}</span>
    <button ref={trigger} type="button" className="language-toggle" aria-label={language==='vi'?'Ngôn ngữ':'Language'} aria-haspopup="listbox" aria-expanded={open} onClick={()=>setOpen(!open)}>
      <img src={'/flags/'+selected.flag+'.svg'} width="24" height="16" alt=""/><span className="language-name">{selected.label}</span><span className="language-code" aria-hidden="true">{selected.value.toUpperCase()}</span><ActionIcon name="chevronDown" size={16} />
    </button>
    {open&&<div className="language-menu" role="listbox" aria-label={language==='vi'?'Ngôn ngữ':'Language'}>{options.map(option=><button key={option.value} type="button" role="option" aria-selected={language===option.value} onClick={()=>choose(option.value)}><img src={'/flags/'+option.flag+'.svg'} width="24" height="16" alt=""/><span>{option.label}</span><span className="language-check" aria-hidden="true">{language===option.value?<ActionIcon name="check" size={16}/>:null}</span></button>)}</div>}
  </div>
}
