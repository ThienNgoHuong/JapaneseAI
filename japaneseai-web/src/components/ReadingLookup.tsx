import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react'
import { createPortal } from 'react-dom'
import { searchVocabulary, type Vocabulary } from '../api/vocabularyApi'
import LoadingSpinner from './LoadingSpinner'
import { FlashcardButton } from './FlashcardComposer'
import { vocabularyDraft, type FlashcardDraft } from '../api/flashcardsApi'
import './ReadingLookup.css'

type LookupView = {
  text: string
  context?: string
  anchor: { left: number; right: number; top: number; bottom: number }
  mode: 'prompt' | 'loading' | 'result' | 'error'
  items?: Vocabulary[]
  error?: string
}

function selectedReadingText(range: Range) {
  const fragment = range.cloneContents()
  fragment.querySelectorAll('rt, rp, script, style').forEach(node => node.remove())
  return (fragment.textContent ?? '').trim().normalize('NFC')
}

// eslint-disable-next-line react-refresh/only-export-components -- Pure selection helper tested independently.
export function readingSelectionContext(range: Range) {
  const element=range.startContainer.nodeType===Node.ELEMENT_NODE?range.startContainer as Element:range.startContainer.parentElement
  const paragraph=element?.closest('p,li,td')
  if(!paragraph||!paragraph.contains(range.endContainer))return selectedReadingText(range)
  const clean=(fragment:DocumentFragment)=>{fragment.querySelectorAll('rt,rp,script,style').forEach(node=>node.remove());return (fragment.textContent??'').normalize('NFC')}
  const prefix=range.cloneRange();prefix.selectNodeContents(paragraph);prefix.setEnd(range.startContainer,range.startOffset)
  const whole=range.cloneRange();whole.selectNodeContents(paragraph)
  const content=clean(whole.cloneContents());const startAt=clean(prefix.cloneContents()).length;const endAt=startAt+selectedReadingText(range).length
  let start=startAt;while(start>0&&!/[。！？\n]/.test(content[start-1]))start--
  let end=endAt;while(end<content.length&&!/[。！？\n]/.test(content[end]))end++
  return content.slice(start,Math.min(content.length,end+1)).trim().slice(0,4000)
}

export default function ReadingLookup({ children, articleId, articleTitle }: { children: ReactNode; articleId?:number; articleTitle?:string }) {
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
    const parent = range.startContainer.nodeType === Node.ELEMENT_NODE ? range.startContainer as Element : range.startContainer.parentElement
    if (parent?.closest('rt, rp')) return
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
        publish({ ...current, mode: 'error', error: error instanceof Error ? error.message : 'Không tải được nghĩa của từ.' })
    }
  }

  function draft(item?:Vocabulary):FlashcardDraft {
    const origin:FlashcardDraft={front:view?.text??'',back:'',example:view?.context??'',sourceKind:articleId?'reading':'manual',sourceId:articleId?String(articleId):undefined,sourceLabel:articleTitle??''}
    return item?vocabularyDraft(item,{...origin,back:[...new Set(item.senses.flatMap(s=>s.vietnameseMeanings))].join('; ')||[...new Set(item.senses.flatMap(s=>s.englishMeanings))].join('; ')}):origin
  }
  const width = view?.mode === 'prompt' ? Math.min(240,window.innerWidth-24) : Math.min(370, window.innerWidth - 24)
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
      role={view.mode === 'prompt' ? undefined : 'dialog'} aria-label={view.mode === 'prompt' ? undefined : `Nghĩa của ${view.text}`} tabIndex={-1}>
      {view.mode === 'prompt' ? <div className="reading-word-toolbar"><button type="button" className="reading-word-trigger" onPointerDown={event => event.preventDefault()} onMouseDown={event => event.preventDefault()} onClick={() => void lookup()}>Tra từ</button><FlashcardButton draft={draft()} onOpened={()=>dismiss(true)}>＋ Flashcard</FlashcardButton></div> : <>
        <header><strong lang="ja">{view.text}</strong><button type="button" className="reading-word-close" aria-label="Đóng nghĩa của từ" onClick={() => { dismiss(true); areaRef.current?.focus({ preventScroll: true }) }}>×</button></header>
        {view.mode === 'loading' && <LoadingSpinner label="Đang tra nghĩa…" />}
        {view.mode === 'error' && <div className="reading-word-message" role="alert"><p>{view.error}</p><button onClick={() => void lookup()}>Thử lại</button></div>}
        {view.mode === 'result' && (!view.items?.length ? <p className="reading-word-message">Chưa tìm thấy từ này trong từ điển.</p> :
          <div className="reading-word-results">{view.items.map(item => <section key={item.id}>
            {(item.word !== view.text || view.items!.length > 1) && <h3 lang="ja">{item.word}</h3>}
            <div className="reading-word-meanings"><span>Tiếng Việt</span><p lang="vi">{[...new Set(item.senses.flatMap(s => s.vietnameseMeanings))].join('; ') || 'Chưa có nghĩa tiếng Việt.'}</p></div>
            <div className="reading-word-meanings"><span>English</span><p lang="en">{[...new Set(item.senses.flatMap(s => s.englishMeanings))].join('; ') || 'Chưa có nghĩa tiếng Anh.'}</p></div><FlashcardButton draft={draft(item)} onOpened={()=>dismiss(true)}>Thêm vào flashcard</FlashcardButton>
          </section>)}</div>)}
        {(view.mode==='error'||(view.mode==='result'&&!view.items?.length))&&<FlashcardButton draft={draft()} onOpened={()=>dismiss(true)}>Tạo flashcard riêng</FlashcardButton>}
      </>}
    </div>, document.body)}
  </>
}
