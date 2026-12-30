import ActionButton from './ActionButton'
import ActionIcon from './ActionIcon'
import type { ReactNode } from 'react'
import { translate as t, useUiLanguage } from '../i18n/language'

export default function PageFeedback({title,description,onRetry,children,kind='error',headingLevel=2}:{title:string;description?:string;onRetry?:()=>void;children?:ReactNode;kind?:'error'|'empty'|'info';headingLevel?:1|2}) {
  useUiLanguage()
  const Heading=headingLevel===1?'h1':'h2'
  const icon = kind === 'error' ? 'alert' : kind === 'empty' ? 'empty' : 'info'
  return <section className={`page-feedback page-feedback--${kind}`} role={kind==='error'?'alert':undefined}>
    <ActionIcon name={icon} size={24} className="page-feedback-icon" />
    <div><Heading>{t(title)}</Heading>{description&&<p>{t(description)}</p>}<div className="page-feedback-actions">{onRetry&&<ActionButton icon="retry" type="button" className="btn btn--secondary" onClick={onRetry}>{t('Thử lại')}</ActionButton>}{children}</div></div>
  </section>
}
