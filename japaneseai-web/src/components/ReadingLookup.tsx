import ActionButton from './ActionButton'
import ActionIcon from './ActionIcon'
import { NotebookButton } from './NotebookComposer'
import { useMeaningLanguage } from './MeaningLanguage'
import { translate as t, useUiLanguage } from '../i18n/language'
import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react'
import { createPortal } from 'react-dom'
import { searchVocabulary, type Vocabulary } from '../api/vocabularyApi'
import LoadingSpinner from './LoadingSpinner'
import { FlashcardButton } from './FlashcardComposer'
import { vocabularyDraft, type FlashcardDraft } from '../api/flashcardsApi'
import './ReadingLookup.css'
import { selectedReadingText, readingSelectionContext } from './readingSelection'

type LookupView = {
  text: string
  context?: string
  anchor: { left: number; right: number; top: number; bottom: number }
  mode: 'prompt' | 'loading' | 'result' | 'error'
  items?: Vocabulary[]
  error?: string
}

// eslint-disable-next-line react-refresh/only-export-components -- Preserve the existing helper import for consumers.
export { readingSelectionContext } from './readingSelection'

export default function ReadingLookup({ children, articleId, articleTitle }: { children: ReactNode; articleId?:number; articleTitle?:string }) {
  useUiLanguage();
  const meanings = useMeaningLanguage()

  const areaRef = useRef<HTMLDivElement>(null)
  const popupRef = useRef<HTMLDivElement>(null)
  const rangeRef = useRef<Range | null>(null)
  const controllerRef = useRef<AbortController | null>(null)
  const [view, setView] = useState<LookupView | null>(null)
  const viewRef = useRef<LookupView | null>(null)
  const publish = useCallback((next: LookupView | null) => { viewRef.current = next; setView(next) }, [])
  const dismiss = useCallback((clearSelection = false) => {
    controllerRef.current?.abort()
    rangeRef.current = null
    publish(null)
    if (clearSelection) window.getSelection()?.removeAllRanges()
  }, [publish])
  const capture = useCallback(() => {
    const area = areaRef.current
    const selection = window.getSelection()
    if (!area || !selection || selection.isCollapsed || !selection.rangeCount) {
      if (viewRef.current?.mode === 'prompt') dismiss()
      return
    }
    const range = selection.getRangeAt(0)
    if (!area.contains(range.startContainer) || !area.contains(range.endContainer)) return
    const text = selectedReadingText(range)
    if (!text || text.length > 80) { dismiss(); return }
    const saved = rangeRef.current
    if (saved && viewRef.current?.text === text && saved.compareBoundaryPoints(Range.START_TO_START, range) === 0 && saved.compareBoundaryPoints(Range.END_TO_END, range) === 0) return
    const rect = range.getBoundingClientRect()
    if (rect.bottom < 0 || rect.top > window.innerHeight) return
    controllerRef.current?.abort()
    rangeRef.current = range.cloneRange()
    publish({ text, context: readingSelectionContext(range), anchor: { left: rect.left, right: rect.right, top: rect.top, bottom: rect.bottom }, mode: 'prompt' })
  }, [dismiss, publish])

  useEffect(() => {
    let timer: ReturnType<typeof setTimeout> | undefined
    const change = () => { clearTimeout(timer); timer = setTimeout(capture, 120) }
    const outside = (event: PointerEvent) => {
      if (event.target instanceof Node && popupRef.current?.contains(event.target)) return
      dismiss(!(event.target instanceof Node && areaRef.current?.contains(event.target)))
    }
    const scroll = (event: Event) => {
      if (event.target instanceof Node && popupRef.current?.contains(event.target)) return
      dismiss(true)
    }
    const keydown = (event: KeyboardEvent) => {
      if (event.key === 'Escape' && viewRef.current) {
        event.preventDefault(); dismiss(true); areaRef.current?.focus({ preventScroll: true })
      }
    }
    document.addEventListener('selectionchange', change)
    document.addEventListener('pointerdown', outside)
    document.addEventListener('keydown', keydown)
    window.addEventListener('scroll', scroll, true)
    window.addEventListener('resize', scroll)
    return () => {
      clearTimeout(timer)
      controllerRef.current?.abort()
      document.removeEventListener('selectionchange', change)
      document.removeEventListener('pointerdown', outside)
      document.removeEventListener('keydown', keydown)
      window.removeEventListener('scroll', scroll, true)
      window.removeEventListener('resize', scroll)
    }
  }, [capture, dismiss])

  const mode = view?.mode
  useEffect(() => {
    if (mode && mode !== 'prompt') popupRef.current?.focus({ preventScroll: true })
  }, [mode])

  async function lookup() {
    const current = viewRef.current
    if (!current) return
    controllerRef.current?.abort()
    const controller = new AbortController()
    controllerRef.current = controller
    publish({ ...current, mode: 'loading', items: undefined, error: undefined })
    try {
      const rows = await searchVocabulary(current.text, controller.signal)
      if (controller.signal.aborted || controllerRef.current !== controller) return
      const exact = rows.filter(row => row.word === current.text || row.kanjiForms.includes(current.text) || row.readings.includes(current.text))
      publish({ ...current, mode: 'result', items: (exact.length ? exact : rows).slice(0, 5) })
    } catch (error) {
      if (!controller.signal.aborted && controllerRef.current === controller)
        publish({ ...current, mode: 'error', error: error instanceof Error ? error.message : t('Không tải được nghĩa của từ.') })
    }
  }

  function draft(item?:Vocabulary):FlashcardDraft {
    const origin:FlashcardDraft={front:view?.text??'',back:'',example:view?.context??'',sourceKind:articleId?'reading':'manual',sourceId:articleId?String(articleId):undefined,sourceLabel:articleTitle??''}
    return item?vocabularyDraft(item,{...origin,back:[...new Set(item.senses.flatMap(s=>s.vietnameseMeanings))].join('; ')||[...new Set(item.senses.flatMap(s=>s.englishMeanings))].join('; ')}):origin
  }
  const width = view?.mode === 'prompt' ? Math.min(340,window.innerWidth-24) : Math.min(370, window.innerWidth - 24)
  const left = view ? Math.max(12, Math.min((view.anchor.left + view.anchor.right - width) / 2, window.innerWidth - width - 12)) : 12
  const anchorTop = view ? Math.max(12, Math.min(view.anchor.top, window.innerHeight - 12)) : 12
  const anchorBottom = view ? Math.max(12, Math.min(view.anchor.bottom, window.innerHeight - 12)) : 12
  const above = window.innerHeight - anchorBottom < 240 && anchorTop > window.innerHeight - anchorBottom
  const style = { left, width, top: above ? undefined : anchorBottom + 8, bottom: above ? window.innerHeight - anchorTop + 8 : undefined,
    maxHeight: Math.max(80, above ? anchorTop - 24 : window.innerHeight - anchorBottom - 24) }
  return <>
    <div ref={areaRef} className="reading-selectable" tabIndex={-1} onPointerUp={capture} onKeyUp={capture}
      onKeyDown={event => { if (event.key === 'Tab' && !event.shiftKey && viewRef.current?.mode === 'prompt') { event.preventDefault(); popupRef.current?.querySelector('button')?.focus() } }}>
      {children}
    </div>
    {view && createPortal(<div ref={popupRef} className={`reading-word-popup${view.mode === 'prompt' ? ' is-prompt' : ''}`} style={style}
      role={view.mode === 'prompt' ? undefined : 'dialog'} aria-label={view.mode === 'prompt' ? undefined : t("Nghĩa của {0}", [view.text])} tabIndex={-1}>
      {view.mode === 'prompt' ? <div className="reading-word-toolbar"><ActionButton icon="search" type="button" className="reading-word-trigger" onPointerDown={event => event.preventDefault()} onMouseDown={event => event.preventDefault()} onClick={() => void lookup()}>{t("Tra từ")}</ActionButton><FlashcardButton preserveSelection draft={draft()} onOpened={()=>dismiss(true)}>{t("Lưu từ")}</FlashcardButton><NotebookButton preserveSelection draft={{word:view.text,context:view.context,sourceLabel:articleTitle}} onOpened={()=>dismiss(true)}/></div> : <>
        <header><strong lang="ja">{view.text}</strong><button type="button" className="reading-word-close" aria-label={t("Đóng nghĩa của từ")} onClick={() => { dismiss(true); areaRef.current?.focus({ preventScroll: true }) }}><ActionIcon name="close" size={16}/></button></header>
        {view.mode === 'loading' && <LoadingSpinner label={t("Đang tra nghĩa…")} />}
        {view.mode === 'error' && <div className="reading-word-message" role="alert"><p>{t(view.error ?? "")}</p><ActionButton icon="retry" onClick={() => void lookup()}>{t("Thử lại")}</ActionButton></div>}
        {view.mode === 'result' && (!view.items?.length ? <p className="reading-word-message">{t("Chưa tìm thấy từ này trong từ điển.")}</p> :
          <div className="reading-word-results">{view.items.map(item => <section key={item.id}>
            {(item.word !== view.text || view.items!.length > 1) && <h3 lang="ja">{item.word}</h3>}
            <div className="reading-word-meanings"><span>{t('Nghĩa')}</span><p>{[...new Set(item.senses.flatMap(meanings))].join('; ') || t('Chưa có nghĩa')}</p></div>
            <div className="reading-word-actions"><FlashcardButton preserveSelection draft={draft(item)} onOpened={()=>dismiss(true)}>{t("Thêm vào flashcard")}</FlashcardButton><NotebookButton preserveSelection draft={{word:item.word,kind:"vocabulary",sourceId:String(item.id),reading:item.readings.join('・'),vietnamese:item.senses.flatMap(x=>x.vietnameseMeanings).join('; '),english:item.senses.flatMap(x=>x.englishMeanings).join('; '),context:view.context,sourceLabel:articleTitle}} onOpened={()=>dismiss(true)}/></div>
          </section>)}</div>)}
        {(view.mode==='error'||(view.mode==='result'&&!view.items?.length))&&<div className="reading-word-fallback"><FlashcardButton preserveSelection draft={draft()} onOpened={()=>dismiss(true)}>{t("Tạo flashcard riêng")}</FlashcardButton><NotebookButton preserveSelection draft={{word:view.text,context:view.context,sourceLabel:articleTitle}} onOpened={()=>dismiss(true)}/></div>}
      </>}
    </div>, document.body)}
  </>
}
