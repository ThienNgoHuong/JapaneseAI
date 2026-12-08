export interface Point { x:number; y:number }
export const distance=(a:Point,b:Point)=>Math.hypot(a.x-b.x,a.y-b.y)
export const pathLength=(points:Point[])=>points.slice(1).reduce((sum,p,i)=>sum+distance(points[i],p),0)
export function resample(points:Point[], count=32):Point[]{
  if(!points.length)return []
  const lengths=[0];for(let i=1;i<points.length;i++)lengths.push(lengths[i-1]+distance(points[i-1],points[i]))
  const total=lengths[lengths.length-1];if(!total)return Array.from({length:count},()=>({...points[0]}))
  let segment=1
  return Array.from({length:count},(_,i)=>{
    const target=total*i/(count-1)
    while(segment<lengths.length-1&&lengths[segment]<target)segment++
    const span=lengths[segment]-lengths[segment-1],ratio=span?(target-lengths[segment-1])/span:0
    return {x:points[segment-1].x+(points[segment].x-points[segment-1].x)*ratio,y:points[segment-1].y+(points[segment].y-points[segment-1].y)*ratio}
  })
}
// Remove sub-pixel pointer jitter before comparing lengths, especially on short kana dots.
export function simplify(points:Point[], tolerance=.01):Point[]{
  if(points.length<3)return points
  const a=points[0],b=points[points.length-1],dx=b.x-a.x,dy=b.y-a.y,denominator=dx*dx+dy*dy
  let maximum=0,index=0,furthest=0,peak=0
  const chord=Math.sqrt(denominator)
  for(let i=1;i<points.length-1;i++){
    // Preserve deliberate backtracking even when every point is collinear.
    const projected=chord?((points[i].x-a.x)*dx+(points[i].y-a.y)*dy)/chord:0
    if(projected>furthest){furthest=projected;peak=i}
    if(peak>0&&furthest-projected>.02)return [...simplify(points.slice(0,peak+1),tolerance).slice(0,-1),...simplify(points.slice(peak),tolerance)]
    const ratio=denominator?Math.max(0,Math.min(1,((points[i].x-a.x)*dx+(points[i].y-a.y)*dy)/denominator)):0
    const error=distance(points[i],{x:a.x+ratio*dx,y:a.y+ratio*dy})
    if(error>maximum){maximum=error;index=i}
  }
  if(maximum<=tolerance)return [a,b]
  return [...simplify(points.slice(0,index+1),tolerance).slice(0,-1),...simplify(points.slice(index),tolerance)]
}
export function checkStroke(input:Point[],expected:Point[]):'pass'|'short'|'direction'|'shape'{
  if(input.some(p=>!Number.isFinite(p.x)||!Number.isFinite(p.y)))return 'shape'
  input=simplify(input)
  const length=pathLength(input),reference=pathLength(expected)
  if(length<.015)return 'short'
  if(!reference || input.some(p=>!Number.isFinite(p.x)||!Number.isFinite(p.y)))return 'shape'
  const actual=resample(input),model=resample(expected)
  const start=distance(actual[0],model[0]),end=distance(actual[31],model[31])
  if(start>.15||end>.15){
    if(distance(actual[0],model[31])<.15 && distance(actual[31],model[0])<.15)return 'direction'
    return 'shape'
  }
  const mean=actual.reduce((sum,p,i)=>sum+distance(p,model[i]),0)/32
  const coverage=model.filter(p=>Math.min(...actual.map(q=>distance(p,q)))<=.10).length/32
  return mean<=.08&&coverage>=.8&&length/reference>=.5&&length/reference<=1.8?'pass':'shape'
}
export const pointsPath=(points:Point[])=>points.map((p,i)=>`${i?'L':'M'}${p.x*1000} ${p.y*1000}`).join(' ')
