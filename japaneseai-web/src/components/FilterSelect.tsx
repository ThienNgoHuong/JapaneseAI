import { useEffect,useId,useRef,useState,type ComponentProps } from 'react'
import { createPortal } from 'react-dom'
import ActionIcon from './ActionIcon'
import './FilterSelect.css'
export default function FilterSelect({children,onMouseDown,onKeyDown,...props}:ComponentProps<'select'>){
 const select=useRef<HTMLSelectElement>(null),menu=useRef<HTMLDivElement>(null),id=useId()
 const typed=useRef({text:'',time:0})
 const [open,setOpen]=useState(false),[active,setActive]=useState(0),[position,setPosition]=useState({left:0,top:0,width:0,maxHeight:300})
 const options=select.current?Array.from(select.current.options):[]
 function close(){setOpen(false);select.current?.focus()}
 function choose(index:number){const node=select.current,option=node?.options[index];if(!node||!option||option.disabled)return;node.value=option.value;node.dispatchEvent(new Event('change',{bubbles:true}));close()}
 function show(){const node=select.current;if(!node||node.disabled)return;const r=node.getBoundingClientRect(),below=innerHeight-r.bottom-12,above=r.top-12,height=Math.min(300,Math.max(below,above));const width=Math.min(Math.max(r.width,200),innerWidth-16);setPosition({left:Math.max(8,Math.min(r.left,innerWidth-width-8)),top:below>=Math.min(240,above)?r.bottom+6:Math.max(8,r.top-Math.min(height,node.options.length*44+12)-6),width,maxHeight:height});setActive(Math.max(0,node.selectedIndex));setOpen(true)}
 useEffect(()=>{if(!open)return;const outside=(e:PointerEvent)=>{if(!select.current?.contains(e.target as Node)&&!menu.current?.contains(e.target as Node))setOpen(false)};const hide=(e:Event)=>{if(e.target instanceof Node&&menu.current?.contains(e.target))return;setOpen(false)};document.addEventListener('pointerdown',outside);window.addEventListener('resize',hide);window.addEventListener('scroll',hide,true);return()=>{document.removeEventListener('pointerdown',outside);window.removeEventListener('resize',hide);window.removeEventListener('scroll',hide,true)}},[open])
 function key(event:React.KeyboardEvent<HTMLSelectElement>){
  onKeyDown?.(event);if(event.defaultPrevented)return
  if(['ArrowDown','ArrowUp','Enter',' '].includes(event.key)){event.preventDefault();if(!open){show();return}if(event.key==='Enter'||event.key===' '){choose(active);return}const direction=event.key==='ArrowDown'?1:-1;let next=active;for(let i=0;i<options.length;i++){next=(next+direction+options.length)%options.length;if(!options[next].disabled)break}setActive(next)}
  else if(event.key==='Escape'){event.preventDefault();close()}else if(event.key==='Tab')setOpen(false)
  else if(open&&event.key.length===1&&!event.ctrlKey&&!event.metaKey){event.preventDefault();const now=Date.now();typed.current={text:(now-typed.current.time<700?typed.current.text:'')+event.key.toLocaleLowerCase(),time:now};const index=options.findIndex(o=>!o.disabled&&o.label.toLocaleLowerCase().startsWith(typed.current.text));if(index>=0)setActive(index)}
 }
 return <span className="filter-select"><span className="filter-select-symbol"><ActionIcon name="filter" size={16}/></span><select {...props} ref={select} aria-expanded={open} aria-controls={open?id:undefined} aria-activedescendant={open?id+'-'+active:undefined} onKeyDown={key} onMouseDown={event=>{onMouseDown?.(event);if(!event.defaultPrevented&&event.button===0){event.preventDefault();select.current?.focus();if(open)setOpen(false);else show()}}}>{children}</select><span className="filter-select-chevron" aria-hidden="true"><ActionIcon name="chevronDown" size={16}/></span>{open&&createPortal(<div ref={menu} id={id} className="filter-select-menu" role="listbox" style={{left:position.left,top:position.top,width:Math.max(position.width,200),maxHeight:position.maxHeight}} aria-label={props['aria-label']}>{options.map((option,index)=><div key={index} id={id+'-'+index} role="option" aria-selected={option.selected} aria-disabled={option.disabled||undefined} className={active===index?'is-active':''} onPointerMove={()=>setActive(index)} onMouseDown={e=>e.preventDefault()} onClick={()=>choose(index)}><span>{option.label}</span>{option.selected&&<ActionIcon name="check" size={16}/>}</div>)}</div>,document.body)}</span>
}
