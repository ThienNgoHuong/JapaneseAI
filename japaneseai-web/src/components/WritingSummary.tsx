import ActionButton, { ActionLink } from './ActionButton'
import { useLearning } from './useLearning'
import { translate as t, useUiLanguage } from '../i18n/language'
import type { WritingProgress } from '../api/writingApi'
import './WritingPractice.css'
export default function WritingSummary(){
  useUiLanguage()
  const {data,error,loading,reload}=useLearning<WritingProgress>('me/writing-practice/progress','writing-changed')
  return <section className="writing-dashboard"><h2>{t('Luyện viết')}</h2>{loading?<p role="status">{t('Đang tải tiến độ…')}</p>:error?<div role="alert"><p>{t('Chưa tải được tiến độ luyện viết.')}</p><ActionButton icon="retry" onClick={reload}>{t('Thử lại')}</ActionButton></div>:<p>{t('{0} lượt hôm nay · {1} chữ đã luyện',[data?.today??0,data?.characters??0])}</p>}<div className="learn-actions">{data?.latest?<ActionLink icon="brush" className="btn btn--primary" to={'/scripts/'+data.latest.script+'?practice=1&symbol='+encodeURIComponent(data.latest.symbol)}>{t('Tiếp tục luyện {0}',[data.latest.symbol])}</ActionLink>:<ActionLink icon="play" className="btn btn--primary" to="/scripts/hiragana?practice=1">{t('Bắt đầu luyện viết')}</ActionLink>}<ActionLink icon="brush" to="/scripts/katakana?practice=1">Katakana</ActionLink><ActionLink icon="brush" to="/scripts/kanji?practice=1">Kanji</ActionLink></div></section>
}
