import { getKanaStrokes } from './kanaStrokeApi'
import { getKanjiStrokes } from './kanjiStrokeApi'
import { learningRequest } from './learningApi'
import type { Point } from '../utils/writingGeometry'
export type WritingScript='hiragana'|'katakana'|'kanji'
export interface WritingInput {operationId:string;script:WritingScript;symbol:string;mode:'trace'|'free';durationSeconds:number;strokeAttempts:number;hints:number}
export interface WritingAttempt extends Omit<WritingInput,'operationId'> {id:string;completedAt:string}
export interface WritingProgress {attempts:number;characters:number;today:number;latest:WritingAttempt|null}
export const writingProgress=(script?:WritingScript,signal?:AbortSignal)=>learningRequest<WritingProgress>('me/writing-practice/progress'+(script?'?script='+script:''),'GET',undefined,signal)
export const saveWriting=(input:WritingInput)=>learningRequest<WritingAttempt>('me/writing-practice/attempts','POST',input)
// Sample real SVG geometry including the root viewBox and all ancestor transforms.
export async function writingModel(script:WritingScript,symbol:string,signal:AbortSignal):Promise<Point[][]>{
  let viewBox='0 0 1024 1024'
  let strokes:{d:string;transform?:string}[][]
  if(script==='kanji'){
    const data=await getKanjiStrokes(symbol,signal);viewBox=data[0].viewBox??'0 0 109 109'
    strokes=data.map(stroke=>[{d:stroke.d,transform:stroke.transform}])
  }else{
    const data=await getKanaStrokes(symbol,signal);viewBox=data.viewBox
    // Extra segments are clipping variants for the same physical stroke (AnimCJK).
    strokes=data.strokes.map(stroke=>[{d:stroke.segments[0].median}])
  }
  signal.throwIfAborted()
  const ns='http://www.w3.org/2000/svg',svg=document.createElementNS(ns,'svg')
  svg.setAttribute('viewBox',viewBox);svg.setAttribute('width','1000');svg.setAttribute('height','1000')
  svg.style.cssText='position:fixed;left:-12000px;top:0;pointer-events:none;opacity:0'
  svg.setAttribute('aria-hidden','true');document.body.appendChild(svg)
  try{return strokes.map(parts=>{
    const result:Point[]=[]
    for(const part of parts){
      const path=document.createElementNS(ns,'path');path.setAttribute('d',part.d)
      if(part.transform)path.setAttribute('transform',part.transform)
      svg.appendChild(path)
      const total=path.getTotalLength(),matrix=path.getCTM()
      if(!matrix||!Number.isFinite(total)||total<=0)throw new Error('Invalid stroke geometry')
      for(let i=0;i<96;i++){const p=path.getPointAtLength(total*i/95).matrixTransform(matrix);result.push({x:p.x/1000,y:p.y/1000})}
      path.remove()
    }
    if(!result.length)throw new Error('Missing stroke geometry')
    return result
  })}finally{svg.remove()}
}
