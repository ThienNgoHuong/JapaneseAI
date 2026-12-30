import ActionIcon from './ActionIcon'
import ActionButton, { ActionLink } from './ActionButton'
import { useEffect, useRef, useState, type PointerEvent } from 'react'
import { useAuth } from './AuthContext'
import { SkeletonBoard } from './LoadingSkeleton'
import KanaStrokeOrder from './KanaStrokeOrder'
import KanjiStrokeOrder from './KanjiStrokeOrder'
import { writingModel, saveWriting, type WritingScript, type WritingInput } from '../api/writingApi'
import { checkStroke, pointsPath, type Point } from '../utils/writingGeometry'
import { translate as t, useUiLanguage } from '../i18n/language'
import './WritingPractice.css'

function Exercise({script,symbol,model,onNext}:{script:WritingScript;symbol:string;model:Point[][];onNext?:()=>void}){
  useUiLanguage()
  const {user}=useAuth()
  const [mode,setMode]=useState<'trace'|'free'>('trace')
  const [accepted,setAccepted]=useState<Point[][]>([])
  const [ink,setInk]=useState<Point[]>([])
  const active=useRef<{pointer:number;points:Point[]}|null>(null)
  const [hint,setHint]=useState(false),[preview,setPreview]=useState(false)
  const [message,setMessage]=useState('Viết nét đầu tiên theo mẫu.')
  const [result,setResult]=useState<WritingInput|null>(null),[saveState,setSaveState]=useState<'idle'|'saving'|'saved'|'error'>('idle')
  const [saveError,setSaveError]=useState('')
  const counters=useRef({attempts:0,hints:0,start:Date.now(),id:crypto.randomUUID()})
  const saveLock=useRef(false), mounted=useRef(true)
  useEffect(()=>{mounted.current=true;return()=>{mounted.current=false}},[])
  const done=accepted.length===model.length
  async function persist(value:WritingInput){
    if(!user||saveLock.current)return
    saveLock.current=true;setSaveState('saving');setSaveError('')
    try{await saveWriting(value);if(mounted.current){setSaveState('saved');window.dispatchEvent(new Event('writing-changed'))}}
    catch(error){if(mounted.current){setSaveState('error');setSaveError((error as Error).message)}}
    finally{saveLock.current=false}
  }
  function reset(nextMode=mode){
    if(saveLock.current)return
    setMode(nextMode);active.current=null;setInk([]);setAccepted([]);setHint(false);setPreview(false);setResult(null);setSaveState('idle');setSaveError('');setMessage('Viết nét đầu tiên theo mẫu.')
    counters.current={attempts:0,hints:0,start:Date.now(),id:crypto.randomUUID()}
  }
  function point(event:PointerEvent<SVGSVGElement>):Point{
    const rect=event.currentTarget.getBoundingClientRect()
    return {x:(event.clientX-rect.left)/rect.width,y:(event.clientY-rect.top)/rect.height}
  }
  function cancel(){active.current=null;setInk([])}
  function down(event:PointerEvent<SVGSVGElement>){
    if(done||preview||active.current||!event.isPrimary||(event.pointerType==='mouse'&&event.button!==0))return
    event.preventDefault();event.currentTarget.setPointerCapture(event.pointerId)
    active.current={pointer:event.pointerId,points:[point(event)]};setInk(active.current.points)
  }
  function move(event:PointerEvent<SVGSVGElement>){
    if(active.current?.pointer!==event.pointerId)return
    active.current.points.push(point(event));if(active.current.points.length>2048)active.current.points=active.current.points.filter((_,i)=>i%2===0);setInk([...active.current.points])
  }
  function up(event:PointerEvent<SVGSVGElement>){
    if(active.current?.pointer!==event.pointerId)return
    const points=[...active.current.points,point(event)];cancel()
    const outcome=checkStroke(points,model[accepted.length])
    if(outcome==='short')return
    counters.current.attempts++
    if(outcome!=='pass'){setMessage(outcome==='direction'?'Hãy viết theo hướng mũi tên.':'Nét chưa khớp. Hãy thử lại hoặc xem gợi ý.');return}
    const next=[...accepted,points];setAccepted(next);setHint(false)
    if(next.length===model.length){
      setMessage('Hoàn thành chữ này!')
      const value:WritingInput={operationId:counters.current.id,script,symbol,mode,durationSeconds:Math.min(7200,Math.floor((Date.now()-counters.current.start)/1000)),strokeAttempts:counters.current.attempts,hints:counters.current.hints}
      setResult(value);void persist(value)
    }else setMessage('Đúng rồi! Viết tiếp nét kế tiếp.')
  }
  const next=model[accepted.length]
  const arrow=next&&next[Math.min(12,next.length-1)]
  return <section className="writing-exercise" aria-label={t('Luyện viết {0}',[symbol])}>
    <header className="writing-heading"><div><span className="writing-eyebrow"><ActionIcon name="brush" size={16}/>{t('LUYỆN VIẾT')}</span><h2 lang="ja">{symbol}</h2></div><span className="writing-sticker" lang="ja" aria-hidden="true">筆</span></header>
    <div className="writing-modes" aria-label={t('Chế độ luyện viết')}>{(['trace','free'] as const).map(value=><ActionButton icon={value==='trace'?'brush':'edit'} type="button" key={value} disabled={saveState==='saving'} aria-pressed={mode===value} onClick={()=>{if(value!==mode)reset(value)}}>{t(value==='trace'?'Tô theo mẫu':'Tự viết')}</ActionButton>)}</div>
    <svg className="writing-board" data-writing-enabled={!done&&!preview} viewBox="0 0 1000 1000" role="img" aria-label={t('Bảng viết {0}. Dùng chuột, bút hoặc cảm ứng.',[symbol])} onPointerDown={down} onPointerMove={move} onPointerUp={up} onPointerCancel={cancel} onLostPointerCapture={cancel}>
      <path className="writing-grid" d="M500 0V1000M0 500H1000M0 0L1000 1000M1000 0L0 1000"/>
      {mode==='trace'&&model.map((stroke,i)=><path key={i} className="writing-model" d={pointsPath(stroke)}/>)}
      {accepted.map((stroke,i)=><path key={i} className="writing-accepted" d={pointsPath(stroke)}/>)}
      {hint&&next&&<g className="writing-hint"><path d={pointsPath(next)}/><circle cx={next[0].x*1000} cy={next[0].y*1000} r="18"/>{arrow&&<path className="writing-arrow" d={`M${next[0].x*1000} ${next[0].y*1000} L${arrow.x*1000} ${arrow.y*1000}`} markerEnd="url(#writing-arrow)"/>}<defs><marker id="writing-arrow" markerWidth="6" markerHeight="6" refX="5" refY="3" orient="auto"><path d="M0 0L6 3L0 6z"/></marker></defs></g>}
      {ink.length>0&&<path className="writing-ink" d={pointsPath(ink)}/>}
    </svg>
    <p className={`writing-feedback${done?' is-complete':''}`} role="status" aria-live="polite"><ActionIcon name={done?'checkCircle':'brush'} size={18}/><span>{t(message)}</span></p>
    <div className="writing-tools">
      <ActionButton icon="hint" type="button" disabled={done||preview} onClick={()=>{counters.current.hints++;setHint(true)}}>{t('Gợi ý nét tiếp theo')}</ActionButton>
      <ActionButton icon={preview?'close':'play'} type="button" aria-expanded={preview} onClick={()=>{cancel();if(!preview)counters.current.hints++;setPreview(!preview)}}>{t(preview?'Đóng mẫu':'Xem mẫu')}</ActionButton>
      <ActionButton icon="undo" type="button" disabled={!accepted.length||done} onClick={()=>{cancel();setAccepted(accepted.slice(0,-1));setHint(false);setMessage('Viết lại nét vừa hoàn tác.')}}>{t('Hoàn tác')}</ActionButton>
      <ActionButton icon="retry" type="button" disabled={saveState==='saving'} onClick={()=>reset()}>{t('Viết lại')}</ActionButton>
    </div>
    {preview&&<div className="writing-preview">{script==='kanji'?<KanjiStrokeOrder literal={symbol}/>:<KanaStrokeOrder symbol={symbol}/>}</div>}
    {done&&<div className="writing-completion"><div className="writing-result-heading"><span className="writing-success-seal"><ActionIcon name="check" size={18}/></span><div><span lang="ja" className="writing-result-kicker">よくできました</span><h3>{t('Một chữ nữa đã được luyện!')}</h3></div></div>
      {!user&&<p>{t('Lượt luyện chỉ lưu trong phiên này.')} <ActionLink icon="login" to="/login">{t('Đăng nhập để lưu tiến độ')}</ActionLink></p>}
      {user&&<p className={`writing-save-status is-${saveState}`} role="status"><ActionIcon name={saveState==='saved'?'checkCircle':saveState==='saving'?'spinner':'save'} size={18} className={saveState==='saving'?'is-spinning':''}/><span>{t(saveState==='saving'?'Đang lưu…':saveState==='saved'?'Đã lưu tiến độ luyện viết.':'Chưa lưu được tiến độ.')}</span></p>}
      {saveState==='error'&&<div className="writing-save-error" role="alert"><p>{t(saveError)}</p><ActionButton icon="retry" onClick={()=>result&&void persist(result)}>{t('Thử lưu lại')}</ActionButton></div>}
      {onNext&&<ActionButton icon="next" className="btn btn--primary writing-next" disabled={saveState==='saving'||saveState==='error'} onClick={onNext}>{t('Chữ tiếp theo')}</ActionButton>}
      <details className="writing-explainer"><summary>{t('Về đánh giá nét viết')}</summary><p>{t('Đây là phản hồi luyện tập gần đúng, không phải chấm thư pháp.')}</p></details>
    </div>}
    <small className="writing-credit">{script==='kanji'?<a href="https://kanjivg.tagaini.net/" target="_blank" rel="noreferrer">KanjiVG · CC BY-SA 3.0</a>:<a href="https://github.com/parsimonhi/animCJK" target="_blank" rel="noreferrer">AnimCJK · LGPL 3.0+</a>}</small>
  </section>
}

export default function WritingPractice({script,symbol,onNext}:{script:WritingScript;symbol:string;onNext?:()=>void}){
  useUiLanguage()
  const [retry,setRetry]=useState(0)
  const key=script+':'+symbol+':'+retry
  const [state,setState]=useState<{key:string;model?:Point[][];error?:string}>({key:''})
  useEffect(()=>{const controller=new AbortController();void writingModel(script,symbol,controller.signal).then(model=>{if(!controller.signal.aborted)setState({key,model})}).catch(()=>{if(!controller.signal.aborted)setState({key,error:'Chưa tải được dữ liệu nét cho chữ này. Hãy thử lại hoặc chọn chữ khác.'})});return()=>controller.abort()},[script,symbol,key])
  if(state.key!==key)return <SkeletonBoard variant="square" label={t('Đang tải nét viết…')}/>
  if(state.error||!state.model?.length)return <div className="writing-unavailable" role="alert"><h2 lang="ja">{symbol}</h2><p>{t(state.error??'Chữ này chưa có dữ liệu nét viết.')}</p><ActionButton icon="retry" onClick={()=>setRetry(x=>x+1)}>{t('Thử lại')}</ActionButton>{onNext&&<ActionButton icon="next" onClick={onNext}>{t('Chữ tiếp theo')}</ActionButton>}</div>
  return <Exercise key={key} script={script} symbol={symbol} model={state.model} onNext={onNext}/>
}
