import {expect,it} from 'vitest'
import {resolveApiUrl} from '../src/api/apiConfig'
it('maps API paths and preserves query strings without changing application routes',()=>{
 expect(resolveApiUrl('/api/auth/me','/gateway/api/')).toBe('/gateway/api/auth/me')
 expect(resolveApiUrl('/api/readings?page=2','https://api.example.test/api')).toBe('https://api.example.test/api/readings?page=2')
 expect(resolveApiUrl('/api/scripts/audio/7')).toBe('/api/scripts/audio/7')
 expect(resolveApiUrl('/readings/1','/gateway')).toBe('/readings/1')
 expect(resolveApiUrl('https://cdn.example.test/a.svg','/gateway')).toBe('https://cdn.example.test/a.svg')
})
it('rejects credential-bearing or ambiguous API configurations',()=>{
 for(const base of ['//untrusted.test/api','https://user:password@example.test/api','/api?secret=x'])expect(()=>resolveApiUrl('/api/auth/me',base)).toThrow()
})
