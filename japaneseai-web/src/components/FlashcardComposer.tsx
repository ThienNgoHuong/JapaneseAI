import ActionButton from './ActionButton'
import ActionIcon from './ActionIcon'
import FilterSelect from './FilterSelect'
import { useMeaningLanguage } from './MeaningLanguage'
import { translate as t, useUiLanguage } from '../i18n/language'
import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react'
import { createPortal } from 'react-dom'
import { listDecks, saveCard, sourceLink, vocabularyDraft, type Deck, type Flashcard, type FlashcardDraft } from '../api/flashcardsApi'
import { searchVocabulary, type Vocabulary } from '../api/vocabularyApi'
import { SkeletonRows } from './LoadingSkeleton'
import FlashcardDeckEditor from './FlashcardDeckEditor'
import './Flashcards.css'

type OpenRequest = { draft: FlashcardDraft; deckId?: string; card?: Flashcard; saved?: () => void }
const Composer = createContext<((request: OpenRequest) => void) | null>(null)
// eslint-disable-next-line react-refresh/only-export-components -- Shared composer event.
export const flashcardsChanged = () => window.dispatchEvent(new Event('flashcards-changed'))
// eslint-disable-next-line react-refresh/only-export-components -- Shared deck-list event.
export const decksChanged = () => window.dispatchEvent(new Event('decks-changed'))
// eslint-disable-next-line react-refresh/only-export-components -- Shared SRS event.
export const srsChanged = () => window.dispatchEvent(new Event('srs-changed'))
export function FlashcardButton({draft,deckId,card,children='Flashcard',onOpened,preserveSelection=false}:{draft:FlashcardDraft;deckId?:string;card?:Flashcard;children?:ReactNode;onOpened?:()=>void;preserveSelection?:boolean}) {
  useUiLanguage()
  const open = useContext(Composer)
  if (!open) return null
  const label = card ? t('Sửa thẻ') : t('Thêm vào flashcard')
  return <button type="button"
    className={`fc-add-button btn btn--secondary${card ? '' : ' fc-add-icon'}`}
    aria-label={label} title={label}
    onPointerDown={event => {if(preserveSelection) event.preventDefault()}}
    onMouseDown={event => {if(preserveSelection) event.preventDefault()}}
    onClick={() => {open({draft,deckId,card});onOpened?.()}}>
    {card ? children : <>
      <ActionIcon name="flashcardAdd" size={20} className="fc-add-card-icon" />
      <span className="fc-add-caption">Flashcard</span>
    </>}
  </button>
}
// eslint-disable-next-line react-refresh/only-export-components -- Context hook for the composer.
export function useFlashcardComposer() { const open=useContext(Composer);if(!open)throw new Error('Missing FlashcardProvider');return open }
export default function FlashcardProvider({children}:{children:ReactNode}) {
  useUiLanguage();

  const [request,setRequest] = useState<OpenRequest|null>(null)
  const [notice,setNotice] = useState<{deckName:string}|null>(null)
  const open=useCallback((next:OpenRequest)=>setRequest(next),[])
  useEffect(()=>{if(!notice)return;const timer=setTimeout(()=>setNotice(null),4000);return()=>clearTimeout(timer)},[notice])
  return <Composer.Provider value={open}>{children}{request&&<ComposerPanel key={request.card?.id??'new'} request={request} close={()=>setRequest(null)} done={name=>{setRequest(null);setNotice({deckName:name});flashcardsChanged();request.saved?.()}}/>}{notice&&<div className="fc-toast" role="status"><ActionIcon name="check" size={16}/><span>{t("Đã lưu thẻ vào {0}.", [notice.deckName])}</span></div>}</Composer.Provider>
}
function ComposerPanel({request,close,done}:{request:OpenRequest;close:()=>void;done:(name:string)=>void}) {
  const meanings = useMeaningLanguage()
  useUiLanguage();

  const [draft,setDraft] = useState<FlashcardDraft>(()=>({front:request.draft.front.slice(0,500),back:request.draft.back.slice(0,8000),reading:request.draft.reading?.slice(0,500)??'',example:request.draft.example?.slice(0,4000)??'',notes:request.draft.notes?.slice(0,4000)??'',sourceKind:request.draft.sourceKind??'manual',sourceId:request.draft.sourceId,sourceLabel:request.draft.sourceLabel?.slice(0,200)??''}))
  const [decks,setDecks] = useState<Deck[]>([])
  const [deckId,setDeckId] = useState(request.deckId??request.card?.deckId??'')
  const [loading,setLoading] = useState(true)
  const [loadError,setLoadError] = useState('')
  const [error,setError] = useState('')
  const [saving,setSaving] = useState(false)
  const [newDeck,setNewDeck] = useState(false)
  const [retry,setRetry] = useState(0)
  const [suggestions,setSuggestions] = useState<Vocabulary[]>([])
  const [looking,setLooking] = useState(false)
  const panel=useRef<HTMLDivElement>(null)
  const deckEditorOpen=useRef(false)
  useEffect(()=>{deckEditorOpen.current=newDeck},[newDeck])
  const busy=useRef(false)
  const dirty=useRef(false)
  const closeRef=useRef(close);useEffect(()=>{closeRef.current=close},[close])
  const lookupController=useRef<AbortController|null>(null)
  useEffect(()=>{
    const controller=new AbortController()
    void listDecks(controller.signal).then(rows=>{if(!controller.signal.aborted){setDecks(rows);setLoading(false);setLoadError('');setDeckId(current=>current||rows[0]?.id||'')}}).catch(e=>{if(!controller.signal.aborted){setLoadError(e.message);setLoading(false)}})
    return()=>controller.abort()
  },[retry])
  useEffect(()=>{
    const previous=document.activeElement instanceof HTMLElement?document.activeElement:null
    const scroll=window.scrollY;const overflow=document.body.style.overflow;document.body.style.overflow='hidden'
    panel.current?.focus({preventScroll:true})
    const askClose=()=>{if(!busy.current&&(!dirty.current||window.confirm(t('Bỏ nội dung thẻ đang nhập?'))))closeRef.current()}
    const key=(event:KeyboardEvent)=>{
      if(deckEditorOpen.current)return
      if(event.key==='Escape'){event.preventDefault();event.stopPropagation();askClose()}
      if(event.key==='Tab'){
        const items=Array.from(panel.current?.querySelectorAll<HTMLElement>('button:not(:disabled),input:not(:disabled),textarea,select,a[href]')??[]).filter(x=>x.getClientRects().length>0)
        const first=items[0],last=items.at(-1)
        if(event.shiftKey&&(document.activeElement===first||document.activeElement===panel.current)){event.preventDefault();last?.focus()}
        else if(!event.shiftKey&&(document.activeElement===last||document.activeElement===panel.current)){event.preventDefault();first?.focus()}
      }
    }
    const unload=(event:BeforeUnloadEvent)=>{if(dirty.current){event.preventDefault();event.returnValue=''}}
    document.addEventListener('keydown',key,true);window.addEventListener('beforeunload',unload)
    return()=>{lookupController.current?.abort();document.body.style.overflow=overflow;document.removeEventListener('keydown',key,true);window.removeEventListener('beforeunload',unload);if(previous?.isConnected)previous.focus({preventScroll:true});else document.querySelector<HTMLElement>('#main-content')?.focus({preventScroll:true});window.scrollTo({top:scroll,behavior:'instant'})}
  },[])
  function dismiss(){if(!saving&&(!dirty.current||window.confirm(t('Bỏ nội dung thẻ đang nhập?'))))close()}
  function change(key:keyof FlashcardDraft,value:string){dirty.current=true;setDraft(previous=>({...previous,[key]:value}))}
  async function submit(event:React.FormEvent){
    event.preventDefault();if(busy.current)return
    setError('');busy.current=true;setSaving(true)
    try{
      const selected=deckId
      if(!selected)throw new Error(t('Hãy chọn hoặc tạo một bộ thẻ.'))
      await saveCard({...draft,deckId:selected,version:request.card?.version},request.card?.id)
      dirty.current=false;done(decks.find(x=>x.id===selected)?.name??'')
    }catch(e){setError(e instanceof Error?e.message:t('Không lưu được thẻ.'))}finally{busy.current=false;setSaving(false)}
  }
  async function lookup(){
    lookupController.current?.abort();const controller=new AbortController();lookupController.current=controller
    const term=draft.front.trim();if(!term)return
    setLooking(true);setError('');setSuggestions([])
    try{const rows=await searchVocabulary(term,controller.signal);if(!controller.signal.aborted){const exact=rows.filter(x=>x.word===term||x.kanjiForms.includes(term)||x.readings.includes(term));setSuggestions((exact.length?exact:rows).slice(0,5));if(!rows.length)setError(t('Chưa có từ này trong từ điển. Bạn vẫn có thể tự nhập mặt sau và lưu thẻ.'))}}
    catch(e){if(!controller.signal.aborted)setError(e instanceof Error?e.message:t('Không tra được nghĩa.'))}
    finally{if(!controller.signal.aborted)setLooking(false)}
  }
  const source=sourceLink(draft)
  return <>{createPortal(<div className="fc-overlay fc-centered" inert={newDeck} style={newDeck?{display:'none'}:undefined} onPointerDown={event=>{if(event.target===event.currentTarget)dismiss()}}><div className="fc-composer" ref={panel} role="dialog" aria-modal="true" aria-labelledby="fc-composer-title" tabIndex={-1}>
    <header className="fc-panel-heading"><div><span className="fc-eyebrow">単語帳 · Flashcards</span><h2 id="fc-composer-title">{request.card?t('Sửa flashcard'):t('Tạo flashcard')}</h2></div><button type="button" className="fc-close" onClick={dismiss} disabled={saving} aria-label={t("Đóng tạo flashcard")}><ActionIcon name="close" size={18}/></button></header>
    <form onSubmit={event=>void submit(event)}><fieldset className="fc-panel-fields" disabled={saving}>
      {loading&&<SkeletonRows rows={2} compact label={t("Đang tải bộ thẻ…")}/>}{loadError&&<div role="alert"><p>{t(loadError)}</p><ActionButton icon="retry" type="button" onClick={()=>setRetry(x=>x+1)}>{t("Tải lại bộ thẻ")}</ActionButton></div>}
      {!loading&&!loadError&&<div className="fc-deck-choice">
        {decks.length>0?<label className="fc-deck-choice-select">{t("Bộ thẻ *")}<FilterSelect value={deckId} disabled={saving} onChange={event=>{dirty.current=true;setDeckId(event.target.value)}}><option value="">{t("Chọn bộ thẻ")}</option>{decks.map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</FilterSelect></label>:<p className="fc-deck-choice-empty">{t("Bạn chưa có bộ thẻ nào. Hãy tạo bộ thẻ mới trước khi thêm từ.")}</p>}
        <ActionButton icon="plus" type="button" className="fc-secondary fc-deck-choice-new" disabled={saving} onClick={()=>setNewDeck(true)}>{t("Tạo bộ thẻ mới")}</ActionButton>
      </div>}
      <fieldset className="fc-card-fields" disabled={!deckId||loading||!!loadError}>
      <div className="fc-face-grid">
        <div className="fc-face-card is-front">
          <span className="fc-face-badge">{t("Mặt trước")} · JP</span>
          <label>{t("Mặt trước *")}<textarea lang="ja" value={draft.front} required maxLength={500} rows={3} onChange={event=>{lookupController.current?.abort();setLooking(false);setSuggestions([]);change('front',event.target.value)}} placeholder={t("Từ, câu hoặc mẫu ngữ pháp")}/></label>
          <label>{t("Cách đọc")}<input lang="ja" value={draft.reading} maxLength={500} onChange={event=>change('reading',event.target.value)} placeholder={t("Không bắt buộc")}/></label>
        </div>
        <div className="fc-face-card is-back">
          <div className="fc-field-heading"><span className="fc-face-badge is-back">{t("Mặt sau *")}</span><ActionButton icon="search" pending={looking} type="button" className="fc-inline-action" onClick={()=>void lookup()} disabled={looking||!draft.front.trim()}>{looking?t('Đang tra…'):t('Tra nghĩa gợi ý')}</ActionButton></div>
          {suggestions.length>0&&<div className="fc-suggestions" aria-label={t("Nghĩa gợi ý")}>{suggestions.map(item=><button type="button" key={item.id} onClick={()=>{const values=vocabularyDraft(item);dirty.current=true;setDraft(previous=>({...previous,back:values.back.slice(0,8000),reading:values.reading?.slice(0,500)}));setSuggestions([])}}><strong lang="ja">{item.word}</strong><span>{item.readings.join('・')}</span><small>{item.senses.flatMap(meanings).slice(0,3).join('; ')}</small></button>)}</div>}
          <textarea aria-label={t("Mặt sau")} value={draft.back} required maxLength={8000} rows={5} onChange={event=>change('back',event.target.value)} placeholder={t("Nghĩa hoặc đáp án do bạn muốn ghi nhớ")}/>
        </div>
      </div>
      <div className="fc-extra-group">
        <details className="fc-extra-card" open={!!draft.example}><summary>{t("Ví dụ / ngữ cảnh")}</summary><textarea aria-label={t("Ví dụ hoặc ngữ cảnh")} lang="ja" value={draft.example} maxLength={4000} rows={2} onChange={event=>change('example',event.target.value)}/></details>
        <details className="fc-extra-card" open={!!draft.notes}><summary>{t("Ghi chú")}</summary><textarea aria-label={t("Ghi chú")} value={draft.notes} maxLength={4000} rows={2} onChange={event=>change('notes',event.target.value)}/></details>
      </div>
      {source&&<p className="fc-source">{t("Nguồn:")} <a href={source} target="_blank" rel="noreferrer">{draft.sourceLabel||draft.front} ↗</a></p>}
      </fieldset>
      {error&&<p className="fc-error" role="alert">{t(error)}</p>}
    </fieldset><footer className="fc-panel-footer"><span>{t("Bạn có thể sửa nội dung theo cách học của mình.")}</span><ActionButton icon="save" pending={saving} type="submit" className="fc-primary btn btn--primary" disabled={saving||loading||!!loadError||!deckId}>{saving?t('Đang lưu…'):t('Lưu thẻ')}</ActionButton></footer></form>
  </div></div>,document.body)}{newDeck&&<FlashcardDeckEditor close={()=>{setNewDeck(false);requestAnimationFrame(()=>panel.current?.focus({preventScroll:true}))}} onSaved={deck=>{setDecks(rows=>[deck,...rows]);setDeckId(deck.id);setError('')}}/>}</>
}
