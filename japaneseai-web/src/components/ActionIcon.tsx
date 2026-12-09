import type { ReactNode } from 'react'
export type ActionIconName='search'|'plus'|'edit'|'trash'|'retry'|'save'|'close'|'next'|'back'|'play'|'eye'|'eyeOff'|'book'|'brush'|'hint'|'undo'|'check'|'bookmark'|'login'|'user'|'mail'|'clock'|'settings'|'pause'|'home'|'external'|'filter'|'globe'|'flag'
const paths:Record<ActionIconName,ReactNode>={
 flag:<path d="M5 22V3c5-4 9 4 15 0v12c-6 4-10-4-15 0"/>,
 search:<><circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4.5 4.5"/></>,
 plus:<><rect x="3" y="3" width="18" height="18" rx="5"/><path d="M12 7v10M7 12h10"/></>,
 edit:<><path d="m15 4 5 5M4 20l5-1L21 7a2 2 0 0 0-5-5L4 14zM13 20h8"/></>,
 trash:<><path d="M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7M14 10v7"/></>,
 retry:<><path d="M3 10a9 9 0 1 1 1 8M3 3v7h7"/></>,
 save:<><path d="M4 3h13l4 4v14H3V3zM7 3v6h9V3M7 21v-8h10v8"/></>,
 close:<path d="m6 6 12 12M6 18 18 6"/>,next:<path d="M4 12h16m-6-6 6 6-6 6"/>,back:<path d="M20 12H4m6-6-6 6 6 6"/>,
 play:<><circle cx="12" cy="12" r="9"/><path d="m10 8 6 4-6 4z"/></>,
 eye:<><path d="M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12Z"/><circle cx="12" cy="12" r="3"/></>,
 eyeOff:<><path d="m3 3 18 18M10 5h2c6 0 10 7 10 7a19 19 0 0 1-3 4M6 6a22 22 0 0 0-4 6s4 7 10 7a12 12 0 0 0 5-1M10 10a3 3 0 0 0 4 4"/></>,
 book:<><path d="M3 4h6l3 2 3-2h6v15h-6l-3 2-3-2H3zM12 6v15"/></>,
 brush:<><path d="m9 13 9-10a2 2 0 0 1 3 3l-9 10M9 13l3 3M9 13c-6-2-4 6-7 7 7 2 12-1 10-4"/></>,
 hint:<><path d="M8 16c0-3-3-3-3-7a7 7 0 0 1 14 0c0 4-3 4-3 7M8 16h8M9 19h6M10 22h4M12 6v5M10 9h4"/></>,
 undo:<><path d="M9 4 3 10l6 6M3 10h11a6 6 0 0 1 0 12"/></>,
 check:<><circle cx="12" cy="12" r="9"/><path d="m7 12 3 3 7-7"/></>,
 bookmark:<path d="M5 3h14v18l-7-4-7 4z"/>,
 login:<><path d="M14 3h7v18h-7M3 12h13m-5-5 5 5-5 5"/></>,
 user:<><circle cx="12" cy="8" r="4"/><path d="M4 21v-2a8 8 0 0 1 16 0v2M19 4h4M21 2v4"/></>,
 mail:<><rect x="2" y="4" width="20" height="16" rx="3"/><path d="m3 6 9 7 9-7"/></>,
 clock:<><circle cx="12" cy="12" r="9"/><path d="M12 6v6l4 2"/></>,
 settings:<><path d="M4 7h16M4 17h16"/><circle cx="9" cy="7" r="3"/><circle cx="15" cy="17" r="3"/></>,
 pause:<><circle cx="12" cy="12" r="9"/><path d="M9 8v8M15 8v8"/></>,
 home:<><path d="m3 10 9-7 9 7M5 9v12h14V9M9 21v-8h6v8"/></>,
 external:<><path d="M14 3h7v7m0-7L10 14M10 3H3v18h18v-7"/></>,
 filter:<><path d="M3 5h18l-7 8v7l-4-2v-5z"/></>,
 globe:<><circle cx="12" cy="12" r="9"/><ellipse cx="12" cy="12" rx="4" ry="9"/><path d="M3 12h18"/></>,
}
export default function ActionIcon({name,className=''}:{name:ActionIconName;className?:string}){
 return <svg className={'action-icon '+className} width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" focusable="false">{paths[name]}</svg>
}
