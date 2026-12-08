import ActionButton from './ActionButton'
import { useCallback, useEffect, useRef, useState } from 'react'
import { learningRequest, type PersonalReading } from '../api/learningApi'
import type { ReadingDetail } from '../api/readingApi'
import { translate as t, useUiLanguage } from '../i18n/language'

export default function ReadingPersonalTools({article,resume}:{article:ReadingDetail;resume:boolean}){
  useUiLanguage()
  const saved=useRef<PersonalReading|null>(null),lock=useRef(false),restored=useRef(false),interacted=useRef(false)
  const [record,setRecord]=useState<PersonalReading|null>(null),[status,setStatus]=useState(''),[failure,setFailure]=useState(''),[loaded,setLoaded]=useState(false),[reload,setReload]=useState(0),[busy,setBusy]=useState(false)
  const position=useCallback(()=>{
    const blocks=[...document.querySelectorAll<HTMLElement>('[data-reading-block]')]
    const target=blocks.find(x=>x.getBoundingClientRect().bottom>120)??blocks.at(-1)
    if(!target)return null
    const rect=target.getBoundingClientRect(),offset=Math.max(0,Math.min(1,(120-rect.top)/Math.max(1,rect.height)))
    return {sectionId:Number(target.dataset.section),blockIndex:Number(target.dataset.block),offset,progress:Math.max(0,Math.min(99.9,(blocks.indexOf(target)+offset)/Math.max(1,blocks.length)*100)),revision:article.revision}
  },[article.revision])
  const restore=useCallback((value:PersonalReading)=>{
    interacted.current=true
    requestAnimationFrame(()=>{
      const element=value.revision===article.revision?document.querySelector<HTMLElement>(`[data-reading-block][data-section="${value.sectionId}"][data-block="${value.blockIndex}"]`):null
      if(element)window.scrollTo({top:window.scrollY+element.getBoundingClientRect().top+element.getBoundingClientRect().height*value.offset-120})
      else{const content=document.querySelector('.reading-content');if(content)window.scrollTo({top:window.scrollY+content.getBoundingClientRect().top+content.getBoundingClientRect().height*value.progress/100-120})}
    })
  },[article.revision])
  useEffect(()=>{
    const ctrl=new AbortController()
    void learningRequest<PersonalReading>('me/readings/'+article.id,'GET',undefined,ctrl.signal).then(value=>{
      if(ctrl.signal.aborted)return
      saved.current=value;setRecord(value);setFailure('');setLoaded(true)
      if(resume&&value.version&&value.status!=='Completed'&&!restored.current){restored.current=true;restore(value)}
    }).catch(e=>{if(!ctrl.signal.aborted)setFailure(e.message)})
    return()=>ctrl.abort()
  },[article.id,reload,resume,restore])
  const save=useCallback(async(patch:object,keepalive=false)=>{
    if(lock.current||!saved.current)return
    lock.current=true;setBusy(true);setStatus('Đang lưu…');setFailure('')
    try{
      const value=await learningRequest<PersonalReading>('me/readings/'+article.id,'PUT',{...patch,version:saved.current.version},undefined,keepalive)
      saved.current=value;setRecord(value);setStatus('Đã lưu tiến độ.');return true
    }catch(e){saved.current=null;setFailure((e as Error).message);setStatus('');return false}
    finally{lock.current=false;setBusy(false)}
  },[article.id])
  useEffect(()=>{
    if(!loaded)return
    const tick=(keepalive=false)=>{
      if(!interacted.current||lock.current||!saved.current||saved.current.status==='Completed')return
      const p=position();if(!p)return
      const previous=saved.current
      if(previous.sectionId===p.sectionId&&previous.blockIndex===p.blockIndex&&Math.abs(previous.offset-p.offset)<.02)return
      void save(p,keepalive)
    }
    const scroll=()=>{interacted.current=true},visibility=()=>{if(document.visibilityState==='hidden')tick(true)},leave=()=>tick(true)
    const timer=setInterval(()=>tick(),10000)
    window.addEventListener('scroll',scroll,{passive:true});document.addEventListener('visibilitychange',visibility);window.addEventListener('pagehide',leave)
    return()=>{clearInterval(timer);window.removeEventListener('scroll',scroll);document.removeEventListener('visibilitychange',visibility);window.removeEventListener('pagehide',leave);tick(true)}
  },[loaded,position,save])
  return <section className="learn-reading-tools" aria-label={t('Tiến độ đọc của tôi')}>
    {!loaded&&!failure&&<p>{t('Đang tải tiến độ…')}</p>}
    {loaded&&<><div className="reading-progress-heading"><div><span className="reading-progress-label">{t('Tiến độ đọc')}</span><strong>{t(record?.status==='Completed'?'Đã đọc':'Đang đọc')}</strong></div><span className="reading-progress-percent">{Math.round(record?.maxProgress??0)}<small>%</small></span></div><progress className="reading-progress-bar" max={100} value={Math.min(100,Math.max(0,record?.maxProgress??0))} aria-label={t('Tiến độ đọc')}/><div className="learn-actions reading-progress-actions"><ActionButton icon={record?.bookmarked?'check':'bookmark'} disabled={busy||!!failure} aria-pressed={record?.bookmarked??false} onClick={()=>void save({bookmarked:!record?.bookmarked})}>{t(record?.bookmarked?'Đã lưu bài':'Lưu bài đọc')}</ActionButton><ActionButton icon={record?.status==='Completed'?'retry':'check'} disabled={busy||!!failure} onClick={()=>{const restarting=record?.status==='Completed';void save({action:restarting?'restart':'complete'}).then(ok=>{if(ok&&restarting)window.scrollTo({top:0})})}}>{t(record?.status==='Completed'?'Đọc lại từ đầu':'Đánh dấu đọc xong')}</ActionButton></div>
      {!resume&&record?.sectionId&&record.status!=='Completed'&&<ActionButton icon="next" className="reading-resume-button" onClick={()=>{restore(record);restored.current=true}}>{t('Tiếp tục từ vị trí đã lưu')}</ActionButton>}
      <p className="learn-muted" role="status">{status?t(status):t('Vị trí đọc tự lưu mỗi 10 giây. Đọc xong cần được đánh dấu thủ công.')}</p></>}
    {failure&&<div role="alert"><p>{failure}</p><ActionButton icon="retry" disabled={busy} onClick={()=>setReload(x=>x+1)}>{t('Tải lại tiến độ')}</ActionButton></div>}
  </section>
}
