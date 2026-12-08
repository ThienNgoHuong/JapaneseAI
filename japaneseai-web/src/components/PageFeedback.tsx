import ActionButton from './ActionButton'
import type { ReactNode } from 'react'
import { translate as t, useUiLanguage } from '../i18n/language'

export default function PageFeedback({title,description,onRetry,children,kind='error',headingLevel=2}:{title:string;description?:string;onRetry?:()=>void;children?:ReactNode;kind?:'error'|'empty'|'info';headingLevel?:1|2}) {
  useUiLanguage()
  const Heading=headingLevel===1?'h1':'h2'
  return <section className={`page-feedback page-feedback--${kind}`} role={kind==='error'?'alert':undefined}>
    <svg className="page-feedback-icon" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.5" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 7v6m0 3h.01"/></svg>
    <div><Heading>{t(title)}</Heading>{description&&<p>{t(description)}</p>}<div className="page-feedback-actions">{onRetry&&<ActionButton icon="retry" type="button" className="btn btn--secondary" onClick={onRetry}>{t('Thử lại')}</ActionButton>}{children}</div></div>
  </section>
}
