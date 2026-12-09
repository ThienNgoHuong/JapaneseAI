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

 const results=[]
 for(const width of [1440,390])for(const route of ['/readings?source=aozora','/notebook','/quiz','/scripts/kanji']){
 await send('Emulation.setDeviceMetricsOverride',{width,height:900,deviceScaleFactor:1,mobile:false})
 await send('Page.navigate',{url:'http://127.0.0.1:5277'+route})
 for(let i=0;i<80;i++){await wait(100);if(await js("!!document.querySelector('.filter-select select')"))break}
 await js("(()=>{const s=document.querySelector('.filter-select select');s.dispatchEvent(new MouseEvent('mousedown',{button:0,bubbles:true,cancelable:true}))})()")
 await wait(100)
 const result=await js("(()=>{const menu=document.querySelector('.filter-select-menu'),r=menu?.getBoundingClientRect();return {open:!!menu,fits:!!r&&r.left>=0&&r.right<=innerWidth&&r.bottom<=innerHeight,selected:menu?.querySelectorAll('[aria-selected=true]').length,overflow:document.documentElement.scrollWidth>innerWidth+1}})()")
 results.push({route,width,...result});if(!result.open||!result.fits||result.overflow)throw Error(JSON.stringify(results))
 const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,'filter-'+route.split('?')[0].replaceAll('/','-')+'-'+width+'.png'),Buffer.from(shot.data,'base64'))
 }console.log(JSON.stringify(results));await send('Browser.close');ws.close()
 }finally{if(child.exitCode===null)child.kill()}
