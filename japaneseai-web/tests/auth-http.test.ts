import { afterEach,expect,it,vi } from 'vitest'
vi.unmock('../src/api/authApi')
import { secureFetch,resetCsrf,login } from '../src/api/authApi'
afterEach(()=>{resetCsrf();vi.unstubAllGlobals()})
it('retrieves CSRF before writes and never stores credentials in localStorage',async()=>{
  const mock=vi.fn().mockResolvedValueOnce(new Response(JSON.stringify({token:'csrf-token'}))).mockResolvedValueOnce(new Response(JSON.stringify({id:'user-a'})))
  vi.stubGlobal('fetch',mock);await login('test@example.test','Password!2026',false)
  expect(mock.mock.calls[0][0]).toBe('/api/auth/csrf')
  const request=mock.mock.calls[1][1] as RequestInit;expect(new Headers(request.headers).get('X-CSRF-TOKEN')).toBe('csrf-token');expect(request.credentials).toBe('same-origin')
  expect(localStorage.length).toBe(0)
})
it('announces session expiry for protected API responses',async()=>{
  const listener=vi.fn();window.addEventListener('auth-expired',listener)
  vi.stubGlobal('fetch',vi.fn().mockResolvedValue(new Response(null,{status:401})))
  await secureFetch('/api/flashcards/decks');expect(listener).toHaveBeenCalledOnce();window.removeEventListener('auth-expired',listener)
})
