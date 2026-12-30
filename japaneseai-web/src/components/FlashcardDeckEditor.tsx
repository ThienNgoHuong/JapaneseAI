import ActionButton from './ActionButton'
import ActionIcon from './ActionIcon'
import { translate as t, useUiLanguage } from '../i18n/language'
import { useEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import { saveDeck, type Deck } from '../api/flashcardsApi'

export default function FlashcardDeckEditor({deck,close,onSaved}:{deck?:Deck;close:()=>void;onSaved?:(deck:Deck)=>void}) {
  useUiLanguage();

  const [name,setName]=useState(deck?.name??'');const [description,setDescription]=useState(deck?.description??'')
  const [busy,setBusy]=useState(false);const [error,setError]=useState('');const panel=useRef<HTMLDivElement>(null)
  const changed=name!==(deck?.name??'')||description!==(deck?.description??'')
  const cancel=()=>{if(!busy&&(!changed||window.confirm(t('Bỏ thay đổi của bộ thẻ?'))))close()}
  const cancelRef=useRef(cancel);useEffect(()=>{cancelRef.current=cancel})
  useEffect(()=>{
    const previous=document.activeElement instanceof HTMLElement?document.activeElement:null
    const overflow=document.body.style.overflow;document.body.style.overflow='hidden';panel.current?.querySelector('input')?.focus()
    const key=(event:KeyboardEvent)=>{
      if(event.key==='Escape'){event.preventDefault();cancelRef.current()}
      if(event.key==='Tab'){const items=Array.from(panel.current?.querySelectorAll<HTMLElement>('button:not(:disabled),input,textarea')??[]);const first=items[0],last=items.at(-1);if(event.shiftKey&&document.activeElement===first){event.preventDefault();last?.focus()}else if(!event.shiftKey&&document.activeElement===last){event.preventDefault();first?.focus()}}
    }
    document.addEventListener('keydown',key);return()=>{document.body.style.overflow=overflow;document.removeEventListener('keydown',key);if(previous?.isConnected)previous.focus({preventScroll:true})}
  },[])
  async function submit(event:React.FormEvent){event.preventDefault();if(busy)return;setBusy(true);setError('');try{const saved=await saveDeck({name,description,version:deck?.version},deck?.id);window.dispatchEvent(new Event('decks-changed'));onSaved?.(saved);close()}catch(e){setError(e instanceof Error?e.message:t('Không lưu được bộ thẻ.'))}finally{setBusy(false)}}
  return createPortal(<div className="fc-overlay fc-centered" onPointerDown={event=>{if(event.target===event.currentTarget)cancel()}}><div className="fc-deck-editor" ref={panel} role="dialog" aria-modal="true" aria-labelledby="fc-deck-title"><header className="fc-panel-heading"><div className="fc-deck-editor-head"><span className="fc-book-mark" aria-hidden="true">帳</span><div><span className="fc-eyebrow">単語帳 · Flashcards</span><h2 id="fc-deck-title">{deck?t('Sửa bộ thẻ'):t('Tạo bộ thẻ')}</h2></div></div><button type="button" className="fc-close" onClick={cancel} disabled={busy} aria-label={t("Đóng bộ thẻ")}><ActionIcon name="close" size={18}/></button></header><form onSubmit={event=>void submit(event)}><div className="fc-deck-editor-body"><label>{t("Tên bộ thẻ *")}<input value={name} onChange={event=>setName(event.target.value)} required maxLength={120} placeholder={t("Ví dụ: Tiếng Nhật ở công ty")}/></label><label>{t("Mô tả")}<textarea value={description} onChange={event=>setDescription(event.target.value)} maxLength={600} rows={3} placeholder={t("Bạn muốn ghi nhớ điều gì?")}/></label>{error&&<p className="fc-error" role="alert">{t(error)}</p>}</div><footer className="fc-deck-editor-footer"><ActionButton icon="close" type="button" className="fc-secondary" disabled={busy} onClick={cancel}>{t("Hủy")}</ActionButton><ActionButton icon="save" pending={busy} className="fc-primary btn btn--primary" disabled={busy}>{busy?t('Đang lưu…'):t('Lưu bộ thẻ')}</ActionButton></footer></form></div></div>,document.body)
}
