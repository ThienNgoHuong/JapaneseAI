/** Maps existing application API paths; external resources and SPA routes stay untouched. */
export function resolveApiUrl(url:string,base=(import.meta.env.VITE_API_BASE_URL||'/api')):string {
 if(url!=='/api'&&!url.startsWith('/api/')&&!url.startsWith('/api?'))return url
 const normalized=base.trim().replace(/\/+$/,'')
 if(!normalized||(!normalized.startsWith('/')&&!/^https?:\/\//.test(normalized))||normalized.startsWith('//')||/[?#]/.test(normalized))throw new Error('Invalid VITE_API_BASE_URL configuration.')
 if(/^https?:/.test(normalized)){const parsed=new URL(normalized);if(parsed.username||parsed.password)throw new Error('API URL must not contain credentials.')}
 return normalized+url.slice(4)
}
export const kanjiVgBaseUrl=(import.meta.env.VITE_KANJIVG_BASE_URL||'https://cdn.jsdelivr.net/gh/KanjiVG/kanjivg@master/kanji').replace(/\/+$/,'')
