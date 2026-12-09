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

 await send('Page.addScriptToEvaluateOnNewDocument',{source:"localStorage.setItem('ohlajapa.meaning-language','en')"})
 await send('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]})
 const saveState=process.argv.find(a=>a.startsWith('--save-state='))?.split('=')[1]
 const results=[]
 for(const width of [1440,390]) for(const script of (saveState?['kanji']:['hiragana','katakana','kanji'])){
  await send('Emulation.setDeviceMetricsOverride',{width,height:width<600?844:1000,deviceScaleFactor:1,mobile:false})
  await send('Page.navigate',{url:`http://127.0.0.1:5277/scripts/${script}?practice=1&symbol=${script==='kanji'?'日':script==='katakana'?'ア':'あ'}&${saveState?'qaWriting='+saveState:'qaGuest=1'}`})
  let ready=false
  for(let i=0;i<100;i++){await wait(100);ready=await js("!!document.querySelector('.writing-board')");if(ready)break}
  if(!ready)throw Error('No writing board '+script+' '+await js('document.body.innerText'))
  const symbol=script==='kanji'?'日':script==='katakana'?'ア':'あ'
  const model=await js(`import('/src/api/writingApi.ts').then(m=>m.writingModel('${script}','${symbol}',new AbortController().signal))`)
  await js("document.querySelector('.writing-board').scrollIntoView({block:'center'})")
  const activeCursor=await js("getComputedStyle(document.querySelector('.writing-board')).cursor")
  if(!activeCursor.includes('writing-brush.svg'))throw Error('Brush cursor is missing')
  const rect=await js("(()=>{const r=document.querySelector('.writing-board').getBoundingClientRect();return {x:r.x,y:r.y,width:r.width,height:r.height}})()")
  async function draw(points,touch=false){
   const coords=p=>({x:rect.x+p.x*rect.width,y:rect.y+p.y*rect.height})
   if(touch){
    await send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[coords(points[0])]})
    for(const point of points.slice(1))await send('Input.dispatchTouchEvent',{type:'touchMove',touchPoints:[coords(point)]})
    await send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]})
   }else{
    await send('Input.dispatchMouseEvent',{type:'mousePressed',...coords(points[0]),button:'left',clickCount:1})
    for(const point of points.slice(1))await send('Input.dispatchMouseEvent',{type:'mouseMoved',...coords(point),button:'left',buttons:1})
    await send('Input.dispatchMouseEvent',{type:'mouseReleased',...coords(points.at(-1)),button:'left',clickCount:1})
   }
   await wait(80)
  }
  await draw([...model[0]].reverse().filter((_,i)=>i%3===0))
  const rejected=await js("document.querySelectorAll('.writing-accepted').length===0")
  for(const points of model)await draw(points.filter((_,i)=>i%3===0||i===points.length-1),width===390)
  if(saveState){for(let i=0;i<70;i++){const ready=await js(`document.querySelector('.writing-save-status')?.classList.contains('is-${saveState==='pending'?'saving':saveState}')`);if(ready)break;await wait(100)}}
  const result=await js("({complete:!!document.querySelector('.writing-completion'),accepted:document.querySelectorAll('.writing-accepted').length,feedback:document.querySelector('.writing-feedback')?.textContent,overflow:document.documentElement.scrollWidth>innerWidth+1,saveState:document.querySelector('.writing-save-status')?.className,brushCursor:getComputedStyle(document.querySelector('.writing-board')).cursor,guest:!!document.querySelector('.writing-completion a[href=\"/login\"]')})")
  result.activeCursor=activeCursor;result.script=script;result.width=width;result.reversedRejected=rejected;results.push(result)
  const clip=await js("(()=>{const r=document.querySelector('.writing-exercise').getBoundingClientRect();return {x:r.x+scrollX,y:r.y+scrollY,width:r.width,height:r.height,scale:1}})()")
  const shot=await send('Page.captureScreenshot',{format:'png',captureBeyondViewport:true,clip})
  fs.writeFileSync(path.join(out,'writing-'+(saveState?saveState+'-':'')+script+'-'+width+'.png'),Buffer.from(shot.data,'base64'))
  console.log(JSON.stringify(result))
  if(!result.complete||!rejected||result.overflow||(!saveState&&!result.guest))throw Error('Writing audit failed '+JSON.stringify(result))
 }
 if(saveState){if(results.some(r=>!r.saveState?.includes('is-'+(saveState==='pending'?'saving':saveState))))throw Error('Wrong save state '+JSON.stringify(results));await send('Browser.close').catch(()=>{});ws.close();process.exitCode=0;}else{
 // Real SVG transform normalization and mild-jitter calibration on all repository Kana fixtures.
 const calibration=await js(`(async()=>{
   const {writingModel}=await import('/src/api/writingApi.ts'),{checkStroke}=await import('/src/utils/writingGeometry.ts');let strokes=0;const failed=[];
   const manifest=await fetch('/kana-strokes/manifest.json').then(r=>r.json());
   for(const item of manifest.items){const model=await writingModel(item.script,item.symbol,new AbortController().signal);for(const points of model){strokes++;const jitter=points.map((p,i)=>({x:p.x+.006*Math.sin(i),y:p.y+.006*Math.cos(i)}));if(checkStroke(jitter,points)!=='pass')failed.push(item.symbol)}}
   return {strokes,failed}
 })()`)
 if(calibration.failed.length)throw Error('Calibration failures '+JSON.stringify(calibration))
 console.log(JSON.stringify({calibration}))
 fs.writeFileSync(path.join(root,'../context/writing-browser.json'),JSON.stringify({results,calibration},null,2))
 await send('Browser.close').catch(()=>{});ws.close()
 }
}finally{if(child.exitCode===null)child.kill()}
