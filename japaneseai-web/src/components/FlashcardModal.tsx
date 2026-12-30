import { translate as t, useUiLanguage } from '../i18n/language'
import ActionIcon from './ActionIcon'
import { useEffect, useId, useRef, type ReactNode } from 'react'
import { createPortal } from 'react-dom'

export default function FlashcardModal({title,children,onClose,busy=false,alert=false,closeOnBackdrop=true,closeOnEscape=true}:{title:string;children:ReactNode;onClose:()=>void;busy?:boolean;alert?:boolean;closeOnBackdrop?:boolean;closeOnEscape?:boolean}) {
  useUiLanguage();

  const titleId=useId()
  const panel=useRef<HTMLDivElement>(null)
  const closeRef=useRef(onClose)
  const busyRef=useRef(busy)
  const escapeRef=useRef(closeOnEscape)
  useEffect(()=>{closeRef.current=onClose;busyRef.current=busy;escapeRef.current=closeOnEscape},[onClose,busy,closeOnEscape])
  useEffect(()=>{
    const previous=document.activeElement instanceof HTMLElement?document.activeElement:null
    const overflow=document.body.style.overflow
    document.body.style.overflow='hidden'
    panel.current?.focus()
    const key=(event:KeyboardEvent)=>{
      if(event.key==='Escape'){event.preventDefault();if(!busyRef.current&&escapeRef.current)closeRef.current()}
      if(event.key==='Tab'){
        const items=Array.from(panel.current?.querySelectorAll<HTMLElement>('button:not(:disabled),a[href],input:not(:disabled),textarea:not(:disabled),select:not(:disabled)')??[])
        const first=items[0],last=items.at(-1)
        if(event.shiftKey&&(document.activeElement===first||document.activeElement===panel.current)){event.preventDefault();last?.focus()}
        else if(!event.shiftKey&&(document.activeElement===last||document.activeElement===panel.current)){event.preventDefault();first?.focus()}
      }
    }
    document.addEventListener('keydown',key)
    return()=>{document.body.style.overflow=overflow;document.removeEventListener('keydown',key);if(previous?.isConnected)previous.focus({preventScroll:true});else document.querySelector<HTMLElement>('#main-content')?.focus({preventScroll:true})}
  },[])
  return createPortal(<div className="fc-overlay fc-centered" onPointerDown={event=>{if(event.target===event.currentTarget&&!busy&&closeOnBackdrop)onClose()}}><div ref={panel} className="fc-modal" role={alert?'alertdialog':'dialog'} aria-modal="true" aria-labelledby={titleId} tabIndex={-1}><header className="fc-panel-heading"><h2 id={titleId}>{t(title)}</h2><button type="button" className="fc-close" disabled={busy} onClick={onClose} aria-label={t("Đóng popup")}><ActionIcon name="close" size={18}/></button></header>{children}</div></div>,document.body)
}
