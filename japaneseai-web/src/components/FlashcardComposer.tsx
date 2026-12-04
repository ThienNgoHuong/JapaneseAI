import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react'
import { createPortal } from 'react-dom'
import { listDecks, saveCard, sourceLink, vocabularyDraft, type Deck, type Flashcard, type FlashcardDraft } from '../api/flashcardsApi'
import { searchVocabulary, type Vocabulary } from '../api/vocabularyApi'
import LoadingSpinner from './LoadingSpinner'
import FlashcardDeckEditor from './FlashcardDeckEditor'
import './Flashcards.css'

type OpenRequest = { draft: FlashcardDraft; deckId?: string; card?: Flashcard; saved?: () => void }
const Composer = createContext<((request: OpenRequest) => void) | null>(null)
// eslint-disable-next-line react-refresh/only-export-components -- Shared composer event.
export const flashcardsChanged = () => window.dispatchEvent(new Event('flashcards-changed'))
export function FlashcardButton({draft,deckId,card,children='Flashcard',onOpened,preserveSelection=false}:{draft:FlashcardDraft;deckId?:string;card?:Flashcard;children?:ReactNode;onOpened?:()=>void;preserveSelection?:boolean}) {
  const open = useContext(Composer)
  if (!open) return null
  const label=card?'Sửa thẻ':'Thêm vào flashcard'
  return <button type="button" className={`fc-add-button btn btn--secondary${card?'':' fc-add-icon'}`} aria-label={label} title={label} onPointerDown={event=>{if(preserveSelection)event.preventDefault()}} onMouseDown={event=>{if(preserveSelection)event.preventDefault()}} onClick={() => { open({draft,deckId,card});onOpened?.() }}>{card?children:<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>}</button>
}
// eslint-disable-next-line react-refresh/only-export-components -- Context hook for the composer.
export function useFlashcardComposer() { const open=useContext(Composer);if(!open)throw new Error('Missing FlashcardProvider');return open }
export default function FlashcardProvider({children}:{children:ReactNode}) {
  const [request,setRequest] = useState<OpenRequest|null>(null)
  const [notice,setNotice] = useState('')
  const open=useCallback((next:OpenRequest)=>setRequest(next),[])
  useEffect(()=>{if(!notice)return;const timer=setTimeout(()=>setNotice(''),4000);return()=>clearTimeout(timer)},[notice])
  return <Composer.Provider value={open}>{children}{request&&<ComposerPanel key={request.card?.id??'new'} request={request} close={()=>setRequest(null)} done={name=>{setRequest(null);setNotice(`Đã lưu thẻ vào ${name}.`);flashcardsChanged();request.saved?.()}}/>}{notice&&<div className="fc-toast" role="status">✓ {notice}</div>}</Composer.Provider>
}
function ComposerPanel({request,close,done}:{request:OpenRequest;close:()=>void;done:(name:string)=>void}) {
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
    const askClose=()=>{if(!busy.current&&(!dirty.current||window.confirm('Bỏ nội dung thẻ đang nhập?')))closeRef.current()}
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
  function dismiss(){if(!saving&&(!dirty.current||window.confirm('Bỏ nội dung thẻ đang nhập?')))close()}
  function change(key:keyof FlashcardDraft,value:string){dirty.current=true;setDraft(previous=>({...previous,[key]:value}))}
  async function submit(event:React.FormEvent){
    event.preventDefault();if(busy.current)return
    setError('');busy.current=true;setSaving(true)
    try{
      const selected=deckId
      if(!selected)throw new Error('Hãy chọn hoặc tạo một bộ thẻ.')
      await saveCard({...draft,deckId:selected,version:request.card?.version},request.card?.id)
      dirty.current=false;done(decks.find(x=>x.id===selected)?.name??'')
    }catch(e){setError(e instanceof Error?e.message:'Không lưu được thẻ.')}finally{busy.current=false;setSaving(false)}
  }
  async function lookup(){
    lookupController.current?.abort();const controller=new AbortController();lookupController.current=controller
    const term=draft.front.trim();if(!term)return
    setLooking(true);setError('');setSuggestions([])
    try{const rows=await searchVocabulary(term,controller.signal);if(!controller.signal.aborted){const exact=rows.filter(x=>x.word===term||x.kanjiForms.includes(term)||x.readings.includes(term));setSuggestions((exact.length?exact:rows).slice(0,5));if(!rows.length)setError('Chưa có từ này trong từ điển. Bạn vẫn có thể tự nhập mặt sau và lưu thẻ.')}}
    catch(e){if(!controller.signal.aborted)setError(e instanceof Error?e.message:'Không tra được nghĩa.')}
    finally{if(!controller.signal.aborted)setLooking(false)}
  }
  const source=sourceLink(draft)
  return <>{createPortal(<div className="fc-overlay fc-centered" inert={newDeck} style={newDeck?{display:'none'}:undefined} onPointerDown={event=>{if(event.target===event.currentTarget)dismiss()}}><div className="fc-composer" ref={panel} role="dialog" aria-modal="true" aria-labelledby="fc-composer-title" tabIndex={-1}>
    <header className="fc-panel-heading"><div><span className="fc-eyebrow">単語帳 · Flashcards</span><h2 id="fc-composer-title">{request.card?'Sửa flashcard':'Tạo flashcard'}</h2></div><button className="fc-close" onClick={dismiss} disabled={saving} aria-label="Đóng tạo flashcard">×</button></header>
    <form onSubmit={event=>void submit(event)}><fieldset className="fc-panel-fields" disabled={saving}>
      {loading&&<LoadingSpinner label="Đang tải bộ thẻ…"/>}{loadError&&<div role="alert"><p>{loadError}</p><button type="button" onClick={()=>setRetry(x=>x+1)}>Tải lại bộ thẻ</button></div>}
      {!loading&&!loadError&&<div className="fc-deck-choice">
        {decks.length>0?<label>Bộ thẻ *<select value={deckId} disabled={saving} onChange={event=>{dirty.current=true;setDeckId(event.target.value)}}><option value="">Chọn bộ thẻ</option>{decks.map(x=><option key={x.id} value={x.id}>{x.name}</option>)}</select></label>:<p>Bạn chưa có bộ thẻ nào. Hãy tạo bộ thẻ mới trước khi thêm từ.</p>}
        <button type="button" className="fc-secondary" disabled={saving} onClick={()=>setNewDeck(true)}>＋ Tạo bộ thẻ mới</button>
      </div>}
      <fieldset className="fc-card-fields" disabled={!deckId||loading||!!loadError}>
      <label>Mặt trước *<textarea lang="ja" value={draft.front} required maxLength={500} rows={2} onChange={event=>{lookupController.current?.abort();setLooking(false);setSuggestions([]);change('front',event.target.value)}} placeholder="Từ, câu hoặc mẫu ngữ pháp"/></label>
      <label>Cách đọc<input lang="ja" value={draft.reading} maxLength={500} onChange={event=>change('reading',event.target.value)} placeholder="Không bắt buộc"/></label>
      <div className="fc-field-heading"><span>Mặt sau *</span><button type="button" className="fc-inline-action" onClick={()=>void lookup()} disabled={looking||!draft.front.trim()}>{looking?'Đang tra…':'Tra nghĩa gợi ý'}</button></div>
      {suggestions.length>0&&<div className="fc-suggestions" aria-label="Nghĩa gợi ý">{suggestions.map(item=><button type="button" key={item.id} onClick={()=>{const values=vocabularyDraft(item);dirty.current=true;setDraft(previous=>({...previous,back:values.back.slice(0,8000),reading:values.reading?.slice(0,500)}));setSuggestions([])}}><strong lang="ja">{item.word}</strong><span>{item.readings.join('・')}</span><small>{item.senses.flatMap(x=>x.vietnameseMeanings.length?x.vietnameseMeanings:x.englishMeanings).slice(0,3).join('; ')}</small></button>)}</div>}
      <textarea aria-label="Mặt sau" value={draft.back} required maxLength={8000} rows={5} onChange={event=>change('back',event.target.value)} placeholder="Nghĩa hoặc đáp án do bạn muốn ghi nhớ"/>
      <details open={!!draft.example}><summary>Ví dụ / ngữ cảnh</summary><textarea aria-label="Ví dụ hoặc ngữ cảnh" lang="ja" value={draft.example} maxLength={4000} rows={3} onChange={event=>change('example',event.target.value)}/></details>
      <details open={!!draft.notes}><summary>Ghi chú</summary><textarea aria-label="Ghi chú" value={draft.notes} maxLength={4000} rows={3} onChange={event=>change('notes',event.target.value)}/></details>
      {source&&<p className="fc-source">Nguồn: <a href={source} target="_blank" rel="noreferrer">{draft.sourceLabel||draft.front} ↗</a></p>}
      </fieldset>
      {error&&<p className="fc-error" role="alert">{error}</p>}
    </fieldset><footer className="fc-panel-footer"><span>Bạn có thể sửa nội dung theo cách học của mình.</span><button type="submit" className="fc-primary btn btn--primary" disabled={saving||loading||!!loadError||!deckId}>{saving?'Đang lưu…':'Lưu thẻ'}</button></footer></form>
  </div></div>,document.body)}{newDeck&&<FlashcardDeckEditor close={()=>{setNewDeck(false);requestAnimationFrame(()=>panel.current?.focus({preventScroll:true}))}} onSaved={deck=>{setDecks(rows=>[deck,...rows]);setDeckId(deck.id);setError('')}}/>}</>
}
