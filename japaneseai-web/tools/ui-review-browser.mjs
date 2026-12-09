// Read-only browser audit against tools/ui-review-server.mjs fixtures.
import fs from 'node:fs'
import path from 'node:path'
import {spawn} from 'node:child_process'
const root=process.cwd(),out=path.join(root,'.taste-skill','application-review')
fs.mkdirSync(out,{recursive:true})
const exe=['C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(fs.existsSync)
if(!exe)throw Error('No local Chrome/Edge found')
const profile=path.join(out,'chrome-'+Date.now())
const child=spawn(exe,['--headless=new','--no-first-run','--no-default-browser-check','--disable-extensions','--remote-debugging-port=0','--user-data-dir='+profile,'--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','about:blank'],{windowsHide:true,stdio:['ignore','ignore','pipe']})
const wait=ms=>new Promise(resolve=>setTimeout(resolve,ms))
let stderr='';child.stderr.on('data',chunk=>stderr+=chunk)
const portFile=path.join(profile,'DevToolsActivePort')
try{
 for(let i=0;i<100&&!fs.existsSync(portFile);i++)await wait(100)
 if(!fs.existsSync(portFile))throw Error('Chrome did not start '+stderr.slice(-500))
 const port=fs.readFileSync(portFile,'utf8').split('\n')[0]
 const targets=await(await fetch(`http://127.0.0.1:${port}/json/list`)).json()
 const ws=new WebSocket(targets.find(t=>t.type==='page').webSocketDebuggerUrl)
 await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject})
 let id=0;const pending=new Map(),errors=[]
 ws.onmessage=event=>{const data=JSON.parse(event.data);if(data.id){const entry=pending.get(data.id);pending.delete(data.id);if(data.error)entry?.reject(Error(data.error.message));else entry?.resolve(data.result)}else if(data.method==='Runtime.exceptionThrown')errors.push(data.params.exceptionDetails.text+' '+(data.params.exceptionDetails.exception?.description||''))}
 function send(method,params={}){return new Promise((resolve,reject)=>{const key=++id;pending.set(key,{resolve,reject});ws.send(JSON.stringify({id:key,method,params}))})}
 async function js(expression){const result=await send('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(result.exceptionDetails)throw Error(result.exceptionDetails.exception?.description||result.exceptionDetails.text);return result.result?.value}
 await send('Page.enable');await send('Runtime.enable')
 const locale=process.argv.find(a=>a.startsWith('--locale='))?.slice(9)||'vi'
 await send('Page.addScriptToEvaluateOnNewDocument',{source:`localStorage.setItem('ohlajapa.meaning-language','${locale==='en'?'en':'vi'}')`})
 await send('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]})
 const routes=[['admin-overview','/admin'],['admin-users','/admin/users'],['admin-ai','/admin/ai'],['admin-users-empty','/admin/users?qaState=empty'],['admin-users-error','/admin/users?qaState=error'],['notebook-empty','/notebook?qaState=empty'],['dashboard','/dashboard'],['notebook','/notebook'],['my-readings','/readings/mine'],['srs','/flashcards/review'],['quiz-session','/quiz/qa-quiz'],['login','/login'],['signup','/signup'],['check-email','/check-email?email=qa@example.test'],['confirm-email','/confirm-email?email=qa@example.test&token=qa'],['forgot','/forgot-password'],['reset','/reset-password?email=qa@example.test&token=qa'],['search','/dictionary'],['vocabulary','/dictionary/1?q=日本語'],['kanji-library','/kanji'],['kanji-detail','/kanji/学?q=学校'],['hiragana','/scripts/hiragana'],['katakana','/scripts/katakana'],['scripts-kanji','/scripts/kanji'],['grammar-list','/grammars'],['grammar-detail','/grammars/1'],['reading-aozora','/readings?source=aozora'],['reading-agency','/readings?source=digital-agency'],['reading-wikipedia','/readings?source=wikipedia'],['reading-detail','/readings/1'],['flashcards','/flashcards'],['deck','/flashcards/qa-deck'],['study','/flashcards/qa-deck/study'],['quiz','/quiz'],['admin','/admin/kanji-quality-reviews'],['translation-reviews','/admin/kanji-reviews'],['empty','/flashcards?qaState=empty'],['error','/dictionary/1?qaState=error'],['loading','/grammars?qaState=loading']]
 const only=process.argv.find(a=>a.startsWith('--only='))?.slice(7).split(',')
 const sizes=(process.argv.find(a=>a.startsWith('--widths='))?.slice(9)||'1440,390').split(',').map(Number)
 const findings=[]
 async function inspect(name,url,width){
  const height=width<600?844:900
  await send('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:false})
  await send('Page.navigate',{url:'http://127.0.0.1:5277'+url})
  for(let i=0;i<70;i++){await wait(100);const ready=await js(`document.readyState==='complete'&&!!document.querySelector('main')&&(${name==='loading'?'true':"!document.querySelector('main .loading-indicator')"})`);if(ready)break}
  await js('document.fonts.ready.then(()=>true)');await wait(300)
  await js('window.scrollTo(0,0)');await wait(150)
  const result=await js(`(()=>{const visible=e=>{const r=e.getBoundingClientRect(),s=getComputedStyle(e);return r.width>0&&r.height>0&&s.visibility!=='hidden'&&s.display!=='none'&&!e.closest('[inert]')};return {header:[...document.querySelectorAll('.header-location,.header-location>div,.header-eyebrow,.header-section')].map(e=>({class:e.className,y:e.getBoundingClientRect().y,height:e.getBoundingClientRect().height,display:getComputedStyle(e).display,position:getComputedStyle(e).position,align:getComputedStyle(e).alignItems,visibility:getComputedStyle(e).visibility})),title:document.querySelector('main h1')?.textContent||'',overflow:document.documentElement.scrollWidth>innerWidth+1,mainCount:document.querySelectorAll('main').length,smallButtons:[...document.querySelectorAll('main button,.meaning-language select')].filter(e=>visible(e)&&!e.disabled).filter(e=>{const r=e.getBoundingClientRect();return r.width<43||r.height<43}).map(e=>({text:(e.getAttribute('aria-label')||e.textContent).trim().slice(0,55),width:Math.round(e.getBoundingClientRect().width),height:Math.round(e.getBoundingClientRect().height)})),images:[...document.images].filter(e=>visible(e)&&e.complete&&!e.naturalWidth).map(e=>e.getAttribute('src')),bodyText:document.querySelector('main')?.textContent.slice(0,150)}})()`)
  const shot=await send('Page.captureScreenshot',{format:'png',captureBeyondViewport:false})
  fs.writeFileSync(path.join(out,name+'-'+width+'.png'),Buffer.from(shot.data,'base64'))
  if(process.argv.includes('--detail')){
   result.detail=await js(`(()=>{const card=document.querySelector('.vocabulary-detail-card')||document.querySelector('.kanji-hero'),action=card?.querySelector('.detail-card-action'),ar=action?.getBoundingClientRect(),cr=card?.getBoundingClientRect();const cols=s=>{const el=document.querySelector(s);return el?getComputedStyle(el).gridTemplateColumns.split(' ').length:null};return {actionAtTopRight:ar&&cr?ar.top-cr.top>=0&&ar.top-cr.top<40&&cr.right-ar.right<40:null,vocabularyColumns:cols('.vocabulary-information-grid'),wordColumns:cols('.kanji-vocabulary-list'),exampleColumns:cols('.example-sentence-content'),selected:document.querySelectorAll('.related-kanji-choice[aria-current="page"]').length,viewingText:/Đang xem|Viewing/.test(document.querySelector('.related-kanji')?.textContent||''),meta:document.querySelector('.kanji-meta')?.textContent,flashcardCaption:document.querySelector('.fc-add-caption')?.textContent}})()`)
   const clip=await js(`(()=>{const e=document.querySelector('.detail-examples');if(!e)return null;const r=e.getBoundingClientRect();return {x:Math.max(0,r.x),y:Math.max(0,r.y+scrollY),width:r.width,height:Math.min(r.height,1000),scale:1}})()`)
   if(clip?.width>0&&clip?.height>0){const crop=await send('Page.captureScreenshot',{format:'png',captureBeyondViewport:true,clip});fs.writeFileSync(path.join(out,'examples-'+name+'-'+width+'.png'),Buffer.from(crop.data,'base64'))}
  }
  if(process.argv.includes('--detail')){
   const wordClip=await js(`(()=>{const e=document.querySelector('.kanji-vocabulary');if(!e)return null;const r=e.getBoundingClientRect();return {x:Math.max(0,r.x),y:Math.max(0,r.y+scrollY),width:r.width,height:Math.min(r.height,1000),scale:1}})()`)
   if(wordClip?.width>0&&wordClip?.height>0){const crop=await send('Page.captureScreenshot',{format:'png',captureBeyondViewport:true,clip:wordClip});fs.writeFileSync(path.join(out,'words-'+name+'-'+width+'.png'),Buffer.from(crop.data,'base64'))}
  }
  if(process.argv.includes('--related')){
   await js(`document.querySelector('.related-kanji-choice:not([aria-current])')?.scrollIntoView({block:'center'})`);await wait(100)
   const rect=await js(`(()=>{const a=document.querySelector('.related-kanji-choice:not([aria-current])');if(!a)return null;const r=a.getBoundingClientRect();return {x:r.right-5,y:r.bottom-5,before:getComputedStyle(a).backgroundColor}})()`)
   if(rect){await send('Input.dispatchMouseEvent',{type:'mouseMoved',x:rect.x,y:rect.y});await wait(180)}
   result.related=await js(`(()=>{const a=document.querySelector('.related-kanji-choice:not([aria-current])'),selected=document.querySelector('.related-kanji-choice[aria-current]'),r=a?.getBoundingClientRect(),parent=a?.parentElement.getBoundingClientRect();return {hoverBackground:a?getComputedStyle(a).backgroundColor:null,hovered:!!a?.matches(':hover'),wholeRow:!!r&&Math.abs(r.width-parent.width)<2&&Math.abs(r.height-parent.height)<2,selectedBackground:selected?getComputedStyle(selected).backgroundColor:null,inlineStrokeControls:document.querySelectorAll('.related-kanji-expand').length,checkIcons:document.querySelectorAll('.related-kanji-check').length}})()`)
   const clip=await js(`(()=>{const e=document.querySelector('.related-kanji');if(!e)return null;const r=e.getBoundingClientRect();return {x:Math.max(0,r.x),y:Math.max(0,r.y+scrollY),width:r.width,height:r.height,scale:1}})()`)
   if(clip){const shot=await send('Page.captureScreenshot',{format:'png',captureBeyondViewport:true,clip});fs.writeFileSync(path.join(out,'related-'+name+'-'+width+'.png'),Buffer.from(shot.data,'base64'))}
  }
  findings.push({name,url,width,...result});console.log(name+' '+width+': '+(result.overflow?'OVERFLOW ':'')+(result.images.length?'BROKEN IMAGE ':'')+result.smallButtons.length+' small controls')
 }
 for(const [name,url]of routes.filter(([name])=>!only||only.includes(name)))for(const width of sizes)await inspect(name,url,width)
 for(const [name,url]of routes.filter(([name])=>!only&&['search','hiragana','reading-detail','study','signup','admin'].includes(name)))for(const width of [320,768])await inspect(name,url,width)

 if(process.argv.includes('--learning')){
  await inspect('notebook-modal-base','/notebook',390)
  await js(`[...document.querySelectorAll('main button')].find(b=>/Thêm mục từ riêng|Create an entry/.test(b.textContent))?.click()`);await wait(200)
  const notebookModal=await js(`(()=>{const d=document.querySelector('[role="dialog"]');return {open:!!d,focusInside:!!d?.contains(document.activeElement),fits:!!d&&d.getBoundingClientRect().right<=innerWidth&&d.getBoundingClientRect().left>=0,smallButtons:[...d?.querySelectorAll('button')??[]].filter(b=>{const r=b.getBoundingClientRect();return r.width<43||r.height<43}).length}})()`)
  const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,'notebook-modal-'+locale+'-390.png'),Buffer.from(shot.data,'base64'))
  await send('Input.dispatchKeyEvent',{type:'keyDown',key:'Escape',code:'Escape'});await wait(100)
  notebookModal.closedWithEscape=await js(`!document.querySelector('[role="dialog"]')`)
  console.log('Notebook modal: '+JSON.stringify(notebookModal))
 }
 // Inspect actual keyboard-driven overlays without posting any data.
 await inspect('interaction-deck','/flashcards/qa-deck',390)
 await js(`document.querySelector('.fc-heading-actions button')?.click()`);await wait(200)
 const modal=await js(`(()=>{const d=document.querySelector('[role="dialog"]');return {open:!!d,focusInside:!!d?.contains(document.activeElement),title:d?.querySelector('h2')?.textContent}})()`)
 await send('Input.dispatchKeyEvent',{type:'keyDown',key:'Escape',code:'Escape'});await wait(100)
 modal.closedWithEscape=await js(`!document.querySelector('[role="dialog"]')`)
 await js(`document.querySelector('.sidebar-toggle')?.click()`);await wait(100)
 const menu=await js(`document.querySelector('.sidebar-toggle')?.getAttribute('aria-expanded')==='true'`)
 await send('Input.dispatchKeyEvent',{type:'keyDown',key:'Escape',code:'Escape'});await wait(100)
 const menuClosed=await js(`document.querySelector('.sidebar-toggle')?.getAttribute('aria-expanded')==='false'`)
 await js(`document.querySelector('.language-toggle')?.click()`);await wait(50)
 await js(`Array.from(document.querySelectorAll('.language-menu [role=option]')).find(e=>e.textContent.includes('English'))?.click()`);await wait(150)
 const english=await js(`document.documentElement.lang==='en'&&document.querySelector('.language-toggle img')?.getAttribute('src')==='/flags/gb.svg'`)
 await js(`document.querySelector('.fc-heading-actions .fc-add-icon')?.click()`);await wait(300)
 const composer=await js(`(()=>{const d=document.querySelector('.fc-composer');return {open:!!d,focusInside:!!d?.contains(document.activeElement),fits:!!d&&d.getBoundingClientRect().right<=innerWidth&&d.getBoundingClientRect().left>=0}})()`)
 if(composer.open){const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,'composer-'+locale+'-390.png'),Buffer.from(shot.data,'base64'))}
 await send('Input.dispatchKeyEvent',{type:'keyDown',key:'Escape',code:'Escape'});await wait(100)
 composer.closedWithEscape=await js(`!document.querySelector('.fc-composer')`)
 await inspect('interaction-reading','/readings/1',390)
 await js(`document.querySelector('.reading-content ruby')?.scrollIntoView({block:'center'})`);await wait(250)
 await js(`(()=>{const n=document.querySelector('.reading-content ruby');if(!n)return;const range=document.createRange();range.selectNodeContents(n);n.dispatchEvent(new PointerEvent('pointerdown',{bubbles:true}));const selection=getSelection();selection.removeAllRanges();selection.addRange(range);n.dispatchEvent(new PointerEvent('pointerup',{bubbles:true}))})()`);await wait(150)
 const lookup={prompt:await js(`!!document.querySelector('.reading-word-trigger')`)}
 await js(`document.querySelector('.reading-word-trigger')?.click()`);await wait(250)
 lookup.result=await js(`!!document.querySelector('.reading-word-results')`)
 if(lookup.result){const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,'reading-popup-'+locale+'-390.png'),Buffer.from(shot.data,'base64'))}
 await inspect('interaction-admin','/admin/kanji-quality-reviews',390)
 await js(`document.querySelector('.review-admin-item')?.click()`);await wait(250)
 const admin=await js(`(()=>{const d=document.querySelector('.review-admin-detail');return {detailVisible:!!d,saveButtonVisible:!![...document.querySelectorAll('button')].find(b=>/Confirm save|Xác nhận lưu/.test(b.textContent))}})()`)
 if(admin.detailVisible){const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,'admin-detail-'+locale+'-390.png'),Buffer.from(shot.data,'base64'))}
 await inspect('interaction-study','/flashcards/qa-deck/study',390)
 await js(`document.querySelector('.fc-study-card')?.click()`);await wait(100)
 const flip=await js(`document.querySelector('.fc-flip-front')?.getAttribute('aria-hidden')==='true'&&document.querySelector('.fc-flip-back')?.getAttribute('aria-hidden')==='false'`)
 const interactions={modal,menu,menuClosed,english,composer,lookup,admin,flip}
 fs.writeFileSync(path.join(root,process.argv.includes('--related')?'../context/related-kanji-browser.json':process.argv.includes('--detail')?'../context/detail-ui-browser.json':locale==='en'?'../context/ui-browser-review-en.json':only?'../context/ui-browser-recheck.json':'../context/ui-browser-review.json'),JSON.stringify({findings,interactions,runtimeErrors:errors},null,2))
 console.log(JSON.stringify({screens:findings.length,overflows:findings.filter(f=>f.overflow).length,brokenImages:findings.filter(f=>f.images.length).length,runtimeErrors:errors.length,interactions}))
 await send('Browser.close').catch(()=>{});ws.close()
}finally{if(child.exitCode===null)child.kill()}
