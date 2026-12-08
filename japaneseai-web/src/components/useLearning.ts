import { useCallback, useEffect, useState } from 'react'
import { learningRequest } from '../api/learningApi'
export function useLearning<T>(path:string,event?:string){
  const [revision,setRevision]=useState(0)
  const key=path+':'+revision
  const [result,setResult]=useState<{key:string;data?:T;error?:string}>({key:''})
  useEffect(()=>{const ctrl=new AbortController();void learningRequest<T>(path,'GET',undefined,ctrl.signal).then(data=>{if(!ctrl.signal.aborted)setResult({key,data})}).catch(e=>{if(!ctrl.signal.aborted)setResult({key,error:e.message})});return()=>ctrl.abort()},[path,key])
  useEffect(()=>{if(!event)return;const change=()=>setRevision(x=>x+1);window.addEventListener(event,change);return()=>window.removeEventListener(event,change)},[event])
  const reload=useCallback(()=>setRevision(x=>x+1),[])
  const update=useCallback((data:T)=>setResult({key,data}),[key])
  return {update,data:key===result.key?result.data:undefined,error:key===result.key?result.error:undefined,loading:key!==result.key,reload}
}
