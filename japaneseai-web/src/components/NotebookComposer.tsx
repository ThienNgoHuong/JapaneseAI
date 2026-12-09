import ActionButton from './ActionButton'
import { createContext, useContext, useEffect, useState, type ReactNode } from 'react'
import FlashcardModal from './FlashcardModal'
import { learningRequest, type NotebookDraft, type NotebookEntry } from '../api/learningApi'
import { translate as t, useUiLanguage } from '../i18n/language'
const Context=createContext<((draft:NotebookDraft)=>void)|null>(null)
export function NotebookButton({draft,preserveSelection=false,onOpened}:{draft:NotebookDraft;preserveSelection?:boolean;onOpened?:()=>void}){
  useUiLanguage();const open=useContext(Context);if(!open)return null
  return <button type="button" className="learn-save-word btn btn--secondary" aria-label={t('Lưu vào sổ từ')} title={t('Lưu vào sổ từ')} onPointerDown={e=>{if(preserveSelection)e.preventDefault()}} onMouseDown={e=>{if(preserveSelection)e.preventDefault()}} onClick={()=>{open(draft);onOpened?.()}}><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" aria-hidden="true"><path d="M4 3h13v18H4zM8 7h5M8 11h3"/><circle cx="19" cy="17" r="5" fill="var(--surface)"/><path d="M19 14v6m-3-3h6"/></svg><span>{t('Sổ từ của tôi')}</span></button>
}
export default function NotebookProvider({children}:{children:ReactNode}){
  useUiLanguage();
  const [draft,setDraft]=useState<NotebookDraft|null>(null);const [notice,setNotice]=useState(false)
  useEffect(()=>{const change=()=>setNotice(true);window.addEventListener('notebook-changed',change);return()=>window.removeEventListener('notebook-changed',change)},[])
  useEffect(()=>{if(!notice)return;const timer=setTimeout(()=>setNotice(false),4000);return()=>clearTimeout(timer)},[notice])
  return <Context.Provider value={setDraft}>{children}{notice&&<div className="fc-toast" role="status">{t('Đã lưu vào sổ từ.')}</div>}{draft&&<NotebookEditor key={draft.id??'new'} draft={draft} close={()=>setDraft(null)}/>}</Context.Provider>
}
export function NotebookEditor({draft,close}:{draft:NotebookDraft;close:()=>void}){
  const language=useUiLanguage();
  const [meaningField]=useState<'vietnamese'|'english'>(()=>language==='vi'?(draft.vietnamese?.trim()?'vietnamese':draft.english?.trim()?'english':'vietnamese'):(draft.english?.trim()?'english':draft.vietnamese?.trim()?'vietnamese':'english'));
  const [form,setForm]=useState({word:draft.word,reading:draft.reading??'',vietnamese:draft.vietnamese??'',english:draft.english??'',notes:draft.notes??'',context:draft.context??'',sourceLabel:draft.sourceLabel??'',status:draft.status??'Learning',kind:draft.kind??'manual',sourceId:draft.sourceId,version:draft.version})
  const [busy,setBusy]=useState(false);const [error,setError]=useState('')
  async function save(){if(busy)return;setBusy(true);setError('');try{await learningRequest<NotebookEntry>('me/notebook'+(draft.id?'/'+draft.id:''),draft.id?'PUT':'POST',form);window.dispatchEvent(new Event('notebook-changed'));close()}catch(e){setError((e as Error).message)}finally{setBusy(false)}}
  return <FlashcardModal title={t(draft.id?'Sửa mục từ':'Lưu vào sổ từ')} busy={busy} onClose={close}><form className="learn-form" onSubmit={e=>{e.preventDefault();void save()}}>
    {(['word','reading'] as const).map((field,i)=><label key={field}>{t(['Từ / chữ','Cách đọc'][i])}<input required={field==='word'} maxLength={field==='word'?300:1000} readOnly={form.kind!=='manual'} value={form[field]} onChange={e=>setForm({...form,[field]:e.target.value})}/></label>)}
    <label>{t('Nghĩa')}<textarea maxLength={3000} readOnly={form.kind!=='manual'} value={form[meaningField]} onChange={e=>setForm({...form,[meaningField]:e.target.value})}/></label>
    {(['notes','context'] as const).map((field,i)=><label key={field}>{t(['Ghi chú','Ngữ cảnh'][i])}<textarea maxLength={3000} value={form[field]} onChange={e=>setForm({...form,[field]:e.target.value})}/></label>)}
    {form.kind!=='manual'&&<p>{t('Nghĩa và cách đọc được lấy từ từ điển. Ghi chú thuộc riêng bạn.')}</p>}
    <label>{t('Trạng thái')}<select value={form.status} onChange={e=>setForm({...form,status:e.target.value as 'Learning'|'Known'})}><option value="Learning">{t('Đang học')}</option><option value="Known">{t('Đã biết')}</option></select></label>
    {error&&<p role="alert">{t(error)}</p>}<footer className="learn-actions"><ActionButton icon="close" type="button" disabled={busy} onClick={close}>{t('Hủy')}</ActionButton><ActionButton icon="save" pending={busy} className="btn btn--primary" disabled={busy}>{t(busy?'Đang lưu…':'Lưu')}</ActionButton></footer>
  </form></FlashcardModal>
}
