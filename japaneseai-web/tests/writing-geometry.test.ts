import { expect,it } from 'vitest'
import { checkStroke,resample,type Point } from '../src/utils/writingGeometry'
const line=[{x:.2,y:.3},{x:.8,y:.3}]
it('accepts a correct stroke at different input sampling rates',()=>{expect(checkStroke(resample(line,100),line)).toBe('pass');expect(checkStroke(line,line)).toBe('pass')})
it('rejects reversed direction, wrong location and long scribbles',()=>{
 expect(checkStroke([...line].reverse(),line)).toBe('direction')
 expect(checkStroke(line.map(p=>({...p,y:p.y+.3})),line)).toBe('shape')
 expect(checkStroke([{x:.2,y:.3},{x:.8,y:.8},{x:.2,y:.8},{x:.8,y:.3}],line)).toBe('shape')
})
it('ignores taps and zero length strokes',()=>{expect(checkStroke([{x:.2,y:.3}],line)).toBe('short');expect(checkStroke([{x:.2,y:.3},{x:.205,y:.3}],line)).toBe('short')})
it('accepts mild handwriting jitter on a curved reference but not a different shape',()=>{
 const curve:Point[]=Array.from({length:80},(_,i)=>({x:.2+.6*i/79,y:.3+.3*Math.sin(Math.PI*i/79)}))
 const jitter=curve.map((p,i)=>({x:p.x+.008*Math.sin(i),y:p.y+.008*Math.cos(i)}))
 expect(checkStroke(jitter,curve)).toBe('pass');expect(checkStroke(line,curve)).toBe('shape')
})
it('checks normalized scale and refuses a too short or too long path',()=>{
 expect(checkStroke([{x:.2,y:.3},{x:.4,y:.3}],line)).toBe('shape')
 expect(checkStroke([{x:.2,y:.3},{x:.7,y:.3},{x:.2,y:.3},{x:.8,y:.3}],line)).toBe('shape')
 expect(resample([{x:.5,y:.5}],32)).toHaveLength(32)
})
