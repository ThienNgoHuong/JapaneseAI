import ActionIcon from './ActionIcon'

export function LearningIcon({name,className=''}:{name:'flame'|'book'|'spark'|'cards';className?:string}){
  return <ActionIcon name={name} size={26} className={className} />
}
export function LearningStamp({mark}:{mark:string}){return <span className="learn-stamp" aria-hidden="true"><span lang="ja">{mark}</span><LearningIcon name="spark"/></span>}
