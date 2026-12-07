import { useSyncExternalStore } from 'react'
import { messages, vietnameseLabels } from './messages'

export type Language = 'vi' | 'en'
const storageKey = 'ohlajapa.meaning-language'
function storedLanguage(): Language {try {return localStorage.getItem(storageKey) === 'en' ? 'en' : 'vi'} catch {return 'vi'}}
let language: Language = storedLanguage()
const listeners = new Set<() => void>()
const subscribe = (listener: () => void) => {listeners.add(listener);return () => {listeners.delete(listener)}}
const snapshot = () => language
export function useUiLanguage() {return useSyncExternalStore(subscribe,snapshot,() => 'vi' as Language)}
export function setLanguage(value: Language) {
  language = value
  try {localStorage.setItem(storageKey,value)} catch {/* Optional persistence. */}
  document.documentElement.lang=value
  listeners.forEach(listener => listener())
}
export function syncStoredLanguage() {setLanguage(storedLanguage())}
const reverse = new Map(Object.entries(messages).map(([vi,en])=>[en,vi]))
export function translate(text: string, values: readonly unknown[] = [], locale: Language = language): string {
  let translated = locale === 'en' ? messages[text] ?? text : vietnameseLabels[text] ?? (messages[text] ? text : reverse.get(text) ?? text)
  translated = translated.replace(/\{(\d+)\}/g, (match,index:string) => Number(index)<values.length ? String(values[Number(index)]) : match)
  return translated
}
