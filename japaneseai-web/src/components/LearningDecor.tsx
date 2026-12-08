import type { ReactNode } from 'react'

export function LearningIcon({name,className=''}:{name:'flame'|'book'|'spark'|'cards';className?:string}){
  const paths:Record<string,ReactNode>={
    flame:<><path d="M13 2c1 5-3 6-3 9-2-1-3-3-3-4-3 3-4 6-4 8a9 9 0 0 0 18 0c0-5-4-9-8-13Z" fill="currentColor" stroke="none"/><path d="M12 12c1 3-2 3-2 5a3 3 0 0 0 6 0c0-2-2-4-4-5Z" className="learn-flame-core" stroke="none"/></>,
    book:<><path d="M3 4h6a4 4 0 0 1 3 2 4 4 0 0 1 3-2h6v15h-6a4 4 0 0 0-3 2 4 4 0 0 0-3-2H3Z"/><path d="M12 6v15M6 8h3M15 8h3M6 12h3M15 12h3"/></>,
    spark:<><path d="m12 3 2.5 6.5L21 12l-6.5 2.5L12 21l-2.5-6.5L3 12l6.5-2.5Z"/><path d="M20 2v4M18 4h4"/></>,
    cards:<><rect x="3" y="6" width="14" height="15" rx="2"/><path d="m8 3 12 2a2 2 0 0 1 1.5 2.5L20 17M7 11h6M7 15h4"/></>,
  }
  return <svg className={className} width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" focusable="false">{paths[name]}</svg>
}
export function LearningStamp({mark}:{mark:string}){return <span className="learn-stamp" aria-hidden="true"><span lang="ja">{mark}</span><LearningIcon name="spark"/></span>}
