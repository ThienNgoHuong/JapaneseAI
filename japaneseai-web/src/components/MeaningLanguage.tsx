import { useEffect, type ReactNode } from 'react'
import { setLanguage, syncStoredLanguage, translate as t, useUiLanguage, type Language } from '../i18n/language'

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
  return <label className="meaning-language"><span className="language-label">{language === 'vi' ? 'Ngôn ngữ' : 'Language'}</span><span className="language-control"><img className="language-flag" src={language === 'vi' ? '/flags/vn.svg' : '/flags/gb.svg'} width="24" height="16" alt="" aria-hidden="true"/><select aria-label={language === 'vi' ? 'Ngôn ngữ' : 'Language'} value={language} onChange={event => setLanguage(event.target.value as Language)}><option value="vi">Tiếng Việt</option><option value="en">English</option></select></span></label>
}
